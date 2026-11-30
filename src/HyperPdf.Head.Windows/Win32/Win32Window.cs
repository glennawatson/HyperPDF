// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using HyperPdf.Head.Windows.Accessibility;
using HyperPdf.Platform.Windows.Shell;
using HyperPdf.Presentation.Input;
using HyperPdf.Rendering.Cpu;
using HyperPdf.Windowing.Accessibility;
using HyperPdf.Windowing.Rendering;
using HyperPdf.Windowing.Windows;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Head.Windows.Win32;

/// <summary>A native Win32 window that draws the page canvas through a render backend and reports its input as <see cref="WindowEvent"/> values.</summary>
[SupportedOSPlatform("windows")]
[DebuggerDisplay("Win32Window: {ClientSize}")]
public sealed unsafe class Win32Window : IPlatformWindow
{
    /// <summary>The window class name.</summary>
    private const string ClassName = "HyperPdfWindow";

    /// <summary>The command that shows a minimised window as it was.</summary>
    private const int RestoreCommand = 9;

    /// <summary>The ShowWindow command that maximises a window.</summary>
    private const int MaximizeCommand = 3;

    /// <summary>The message that carries the files dropped on the window.</summary>
    private const uint DropFiles = 0x0233;

    /// <summary>The WS_OVERLAPPEDWINDOW style.</summary>
    private const uint OverlappedWindow = 0x00CF0000;

    /// <summary>The CW_USEDEFAULT position and size.</summary>
    private const int UseDefault = unchecked((int)0x80000000);

    /// <summary>The SW_SHOW command.</summary>
    private const int ShowCommand = 5;

    /// <summary>The slot of the user data in the window, GWLP_USERDATA.</summary>
    private const int UserDataSlot = -21;

    /// <summary>The WM_NCCREATE message, which carries the creation parameter.</summary>
    private const uint NonClientCreate = 0x0081;

    /// <summary>The WM_GETOBJECT message, which assistive technologies use to ask for the window's accessible object.</summary>
    private const uint GetObjectMessage = 0x003D;

    /// <summary>The WM_ERASEBKGND message.</summary>
    private const uint EraseBackground = 0x0014;

    /// <summary>The WM_SETCURSOR message.</summary>
    private const uint SetCursorMessage = 0x0020;

    /// <summary>The size of a WNDCLASSEXW in bytes on 64-bit Windows.</summary>
    private const int WindowClassSize = 80;

    /// <summary>The size of a MSG in bytes on 64-bit Windows.</summary>
    private const int MessageSize = 48;

    /// <summary>The size of a BITMAPINFOHEADER in bytes.</summary>
    private const int BitmapHeaderSize = 40;

    /// <summary>The number of ints in a POINT.</summary>
    private const int PointSize = 2;

    /// <summary>The PM_REMOVE flag.</summary>
    private const uint RemoveMessage = 1;

    /// <summary>The QS_ALLINPUT wake mask.</summary>
    private const uint AllInput = 0x04FF;

    /// <summary>The WM_DPICHANGED message.</summary>
    private const uint DpiChanged = 0x02E0;

    /// <summary>The mask of the dots per inch in the first parameter of WM_DPICHANGED.</summary>
    private const nuint DpiMask = 0xFFFF;

    /// <summary>DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2: the window draws at each display's own scale instead of being stretched by Windows.</summary>
    private const nint PerMonitorAware = -4;

    /// <summary>SWP_NOZORDER and SWP_NOACTIVATE: the window keeps its place in the stack and does not take the focus.</summary>
    private const uint KeepOrderAndFocus = 0x0014;

    /// <summary>The index of the right edge in a RECT.</summary>
    private const int RightIndex = 2;

    /// <summary>The index of the bottom edge in a RECT.</summary>
    private const int BottomIndex = 3;

    /// <summary>The window handle.</summary>
    private readonly long _window;

    /// <summary>Carries the window's events to whoever follows the window.</summary>
    private readonly Signal<WindowEvent> _events = new();

    /// <summary>Carries the files dropped on the window, on the thread that pumps it.</summary>
    private readonly Signal<string[]> _drops = new();

    /// <summary>The render backend, made once the window exists. It is still <see langword="null"/> while Windows sends the messages of window creation.</summary>
    private readonly IRenderBackend? _backend;

    /// <summary>What the settings ask the window to draw with.</summary>
    private readonly RenderBackendPreference _preference;

    /// <summary>The GCHandle that lets the window procedure find this instance.</summary>
    private GCHandle _self;

    /// <summary>The cursor shown over the client area.</summary>
    private long _cursor;

    /// <summary>The size of the drawing area.</summary>
    private SurfaceSize _size = new(Win32Cursors.InitialWidth, Win32Cursors.InitialHeight);

    /// <summary>The device pixels of one layout unit on the display the window is on.</summary>
    private double _scale = 1;

    /// <summary>Where the window was before it filled the screen, or <see langword="null"/> while it does not.</summary>
    private Win32Placement? _windowed;

    /// <summary>One once the window is disposed.</summary>
    private int _disposed;

    /// <summary>Whether Windows has a leave notification armed for this window.</summary>
    private bool _trackingLeave;

    /// <summary>Initializes a new instance of the <see cref="Win32Window"/> class.</summary>
    /// <param name="preference">What the settings ask for.</param>
    /// <param name="accessibility">The bridge that publishes this window to UI Automation.</param>
    /// <exception cref="PlatformNotSupportedException">The window could not be created.</exception>
    public Win32Window(RenderBackendPreference preference, IAccessibilityBridge accessibility)
    {
        ArgumentNullException.ThrowIfNull(accessibility);
        _preference = preference;
        Accessibility = accessibility;
        _self = GCHandle.Alloc(this);
        _cursor = NativeMethods.LoadCursor(0, Win32Cursors.Arrow);
        var instance = NativeMethods.GetModuleHandle(null);
        RegisterClass(instance);

        // Without this Windows draws the window at 96 dots per inch and stretches it, which blurs text on a scaled display.
        // The call fails harmlessly when the process already chose, as an application manifest does.
        _ = NativeMethods.SetProcessDpiAwarenessContext(PerMonitorAware);
        _window = NativeMethods.CreateWindow(
            0,
            ClassName,
            "HyperPDF",
            OverlappedWindow,
            UseDefault,
            UseDefault,
            Win32Cursors.InitialWidth,
            Win32Cursors.InitialHeight,
            0,
            0,
            instance,
            GCHandle.ToIntPtr(_self));
        if (_window == 0)
        {
            _self.Free();
            throw new PlatformNotSupportedException("Windows could not create the window.");
        }

        // Files dropped on the window arrive as messages once the window says it takes them.
        NativeMethods.DragAcceptFiles((nint)_window, 1);

        // The Direct3D swap chain belongs to the window, so the backend is made once the window exists.
        _scale = DisplayScale.FromDpi(NativeMethods.GetDpiForWindow((nint)_window));
        _size = ReadClientSize();
        _backend = RenderBackendSelector.Choose(
            preference,
            this,
            static window => Win32GpuBackends.Start(window._preference, (nint)window._window),
            static window => new CpuRenderBackend(window.Present)).Backend;
        _backend.Resize(_size);
        (accessibility as IWin32AccessibilityBridge)?.AttachWindow(_window);
    }

    /// <inheritdoc/>
    public SurfaceSize ClientSize => _size;

    /// <inheritdoc/>
    public double Scale => _scale;

    /// <inheritdoc/>
    public bool IsMaximized => NativeMethods.IsZoomed((nint)_window) != 0;

    /// <inheritdoc/>
    public long NativeHandle => _window;

    /// <inheritdoc/>
    public ScreenPoint ScreenOrigin
    {
        get
        {
            // The point starts as the corner of the client area, and Windows turns it into screen pixels in place.
            int* point = stackalloc int[PointSize];
            return Volatile.Read(ref _disposed) == 0 && NativeMethods.ClientToScreen((nint)_window, point) != 0 ? new(point[0], point[1]) : default;
        }
    }

    /// <inheritdoc/>
    public IRenderBackend Backend => _backend ?? throw new InvalidOperationException("The window is not open yet.");

    /// <inheritdoc/>
    public IAccessibilityBridge Accessibility { get; }

    /// <inheritdoc/>
    public IObservable<WindowEvent> Events => _events;

    /// <inheritdoc/>
    public IObservable<string[]> FileDrops => _drops;

    /// <summary>Gets the native window handle, for tests and for code that talks to the shell about this window.</summary>
    internal long WindowHandle => _window;

    /// <inheritdoc/>
    public IObservable<string[]> PickPaths(FilePickerRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Signal.Defer(() => Signal.Return(CommonItemDialog.Choose((nint)_window, request.Folder, request.SaveName, request.Multiple, request.Directories, request.Title)));
    }

    /// <inheritdoc/>
    public void SetTitle(string title)
    {
        ArgumentNullException.ThrowIfNull(title);
        _ = NativeMethods.SetWindowText((nint)_window, title);
    }

    /// <inheritdoc/>
    public void Raise()
    {
        // A minimised window is restored first, because a minimised window cannot take the front.
        if (NativeMethods.IsIconic((nint)_window) != 0)
        {
            _ = NativeMethods.ShowWindow((nint)_window, RestoreCommand);
        }

        _ = NativeMethods.SetForegroundWindow((nint)_window);
    }

    /// <inheritdoc/>
    public void SetFullScreen(bool on)
    {
        if (on == _windowed.HasValue)
        {
            return;
        }

        if (on)
        {
            _windowed = Win32FullScreen.Enter((nint)_window);
            return;
        }

        Win32FullScreen.Leave((nint)_window, _windowed!.Value);
        _windowed = null;
    }

    /// <inheritdoc/>
    public void SetMaximized(bool on) => _ = NativeMethods.ShowWindow((nint)_window, on ? MaximizeCommand : RestoreCommand);

    /// <inheritdoc/>
    public void SetSize(int width, int height)
    {
        if (width <= 0 || height <= 0)
        {
            return;
        }

        // The resize arrives as a size message, which resizes the drawing area the way a drag of the edge does.
        Win32WindowSize.SetClient((nint)_window, (int)Math.Round(width * Scale), (int)Math.Round(height * Scale));
    }

    /// <inheritdoc/>
    public void SetCursor(ViewerCursor cursor)
    {
        _cursor = NativeMethods.LoadCursor(0, Win32Cursors.For(cursor));
        _ = NativeMethods.SetCursor((nint)_cursor);
    }

    /// <inheritdoc/>
    public void SetClipboardText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        _ = Win32Clipboard.SetText((nint)_window, text);
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public string? GetClipboardText() => Win32Clipboard.GetText((nint)_window);

    /// <inheritdoc/>
    public void RequestFrame()
    {
        if (Volatile.Read(ref _disposed) == 0)
        {
            // Windows answers with one paint message however many requests arrive before it, which is the frame.
            _ = NativeMethods.InvalidateRect((nint)_window, null, 0);
        }
    }

    /// <inheritdoc/>
    public void Wake()
    {
        if (Volatile.Read(ref _disposed) == 0)
        {
            // An empty message is enough to end the wait in PumpEvents.
            _ = NativeMethods.PostMessage((nint)_window, 0, 0, 0);
        }
    }

    /// <inheritdoc/>
    public void Show() => _ = NativeMethods.ShowWindow((nint)_window, ShowCommand);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Close() => Dispose();

    /// <inheritdoc/>
    public void PumpEvents(int timeoutMilliseconds)
    {
        // A negative time waits without limit, which is what the same bits mean to Windows.
        if (timeoutMilliseconds != 0)
        {
            _ = NativeMethods.WaitForMessage(0, null, (uint)timeoutMilliseconds, AllInput, 0);
        }

        byte* message = stackalloc byte[MessageSize];
        while (NativeMethods.PeekMessage(message, 0, 0, 0, RemoveMessage) != 0)
        {
            _ = NativeMethods.TranslateMessage(message);
            _ = NativeMethods.DispatchMessage(message);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _backend?.Dispose();
        Accessibility.Dispose();
        _events.Dispose();
        _drops.Dispose();
        _ = NativeMethods.SetWindowLongPtr((nint)_window, UserDataSlot, 0);
        _ = NativeMethods.DestroyWindow((nint)_window);
        _self.Free();
    }

    /// <summary>The window procedure shared by every window of the class.</summary>
    /// <param name="window">The window.</param>
    /// <param name="message">The message.</param>
    /// <param name="primary">The first parameter.</param>
    /// <param name="secondary">The second parameter.</param>
    /// <returns>The result for the message.</returns>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint WindowProcedure(nint window, uint message, nuint primary, nint secondary)
    {
        if (message == NonClientCreate)
        {
            _ = NativeMethods.SetWindowLongPtr(window, UserDataSlot, *(nint*)secondary);
        }

        var target = NativeMethods.GetWindowLongPtr(window, UserDataSlot);
        return target == 0
            ? NativeMethods.DefWindowProc(window, message, primary, secondary)
            : ((Win32Window)GCHandle.FromIntPtr(target).Target!).Handle(window, message, primary, secondary);
    }

    /// <summary>Registers the window class. A class that already exists from an earlier window is reused.</summary>
    /// <param name="instance">The module handle.</param>
    private static void RegisterClass(nint instance)
    {
        byte* windowClass = stackalloc byte[WindowClassSize];
        new Span<byte>(windowClass, WindowClassSize).Clear();
        fixed (char* name = ClassName)
        {
            *(uint*)windowClass = WindowClassSize;
            *(delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nint>*)(windowClass + Win32Cursors.ProcedureOffset) = &WindowProcedure;
            *(nint*)(windowClass + Win32Cursors.InstanceOffset) = instance;
            *(char**)(windowClass + Win32Cursors.ClassNameOffset) = name;
            _ = NativeMethods.RegisterClass(windowClass);
        }
    }

    /// <summary>Handles a message for this window.</summary>
    /// <param name="window">The window.</param>
    /// <param name="message">The message.</param>
    /// <param name="primary">The first parameter.</param>
    /// <param name="secondary">The second parameter.</param>
    /// <returns>The result.</returns>
    private nint Handle(nint window, uint message, nuint primary, nint secondary)
    {
        if (message == EraseBackground)
        {
            return 1;
        }

        if (message == GetObjectMessage && Accessibility is IWin32AccessibilityBridge bridge && bridge.TryAnswerGetObject(window, primary, secondary, out var answer))
        {
            return answer;
        }

        if (message == SetCursorMessage && (secondary & Win32Cursors.HitTestMask) == Win32Cursors.ClientHit)
        {
            _ = NativeMethods.SetCursor((nint)_cursor);
            return 1;
        }

        if (message == DropFiles)
        {
            _drops.OnNext(Win32Drops.Read((nint)primary));
            return 0;
        }

        if (message == DpiChanged)
        {
            ApplyDpi(window, primary, secondary);
            return 0;
        }

        var windowEvent = Win32MessageReader.Read(message, primary, secondary, Win32Cursors.Modifiers());
        if (windowEvent.Kind == WindowEventKind.None)
        {
            return NativeMethods.DefWindowProc(window, message, primary, secondary);
        }

        Apply(window, windowEvent);
        _events.OnNext(windowEvent);

        // A close request is for the viewer to answer, so the window is not destroyed here.
        return 0;
    }

    /// <summary>Follows a change of display scale: the window moved to a display with another scale, or the user changed the setting.</summary>
    /// <param name="window">The window.</param>
    /// <param name="primary">The new dots per inch, in the low word.</param>
    /// <param name="secondary">A pointer to the rectangle Windows suggests for the window at the new scale.</param>
    private void ApplyDpi(nint window, nuint primary, nint secondary)
    {
        _scale = DisplayScale.FromDpi(primary & DpiMask);
        var suggested = (int*)secondary;
        if (suggested is not null)
        {
            // Taking the suggested rectangle keeps the window the same physical size, and its size message resizes the backend.
            _ = NativeMethods.SetWindowPos(window, 0, suggested[0], suggested[1], suggested[RightIndex] - suggested[0], suggested[BottomIndex] - suggested[1], KeepOrderAndFocus);
        }

        // The controls are laid out for the scale, so they are laid out again even when the size in pixels stayed the same.
        _events.OnNext(new(WindowEventKind.Resized, _size.Width, _size.Height, 0, 0));
    }

    /// <summary>Keeps the window's own state in step with an event.</summary>
    /// <param name="window">The window.</param>
    /// <param name="windowEvent">The event.</param>
    private void Apply(nint window, in WindowEvent windowEvent)
    {
        if (windowEvent.Kind == WindowEventKind.Resized)
        {
            // Windows sends the first size while the window is being created, before there is a backend to resize.
            _size = new(windowEvent.X, windowEvent.Y);
            _backend?.Resize(_size);
        }
        else if (windowEvent.Kind == WindowEventKind.Exposed)
        {
            _ = NativeMethods.ValidateRect(window, null);
        }
        else if (windowEvent.Kind == WindowEventKind.PointerMoved && !_trackingLeave)
        {
            var request = new TrackMouseRequest(window);
            _trackingLeave = NativeMethods.TrackMouseEvent(&request) != 0;
        }
        else if (windowEvent.Kind == WindowEventKind.PointerLeft)
        {
            _trackingLeave = false;
        }
    }

    /// <summary>Reads the client area size.</summary>
    /// <returns>The size.</returns>
    private SurfaceSize ReadClientSize()
    {
        int* rect = stackalloc int[4];
        _ = NativeMethods.GetClientRect((nint)_window, rect);
        return new(rect[2] - rect[0], rect[3] - rect[1]);
    }

    /// <summary>Copies a finished frame to the window.</summary>
    /// <param name="pixels">The premultiplied BGRA frame.</param>
    /// <param name="size">The frame size.</param>
    /// <param name="stride">The bytes per line.</param>
    private void Present(ReadOnlySpan<byte> pixels, SurfaceSize size, int stride)
    {
        if (Volatile.Read(ref _disposed) != 0 || size.IsEmpty || _window == 0)
        {
            return;
        }

        byte* info = stackalloc byte[BitmapHeaderSize];
        Win32Cursors.WriteBitmapHeader(info, size);
        var deviceContext = NativeMethods.GetDeviceContext((nint)_window);
        fixed (byte* bits = pixels)
        {
            _ = NativeMethods.SetDIBitsToDevice(deviceContext, 0, 0, (uint)size.Width, (uint)size.Height, 0, 0, 0, (uint)size.Height, bits, info, 0);
        }

        _ = NativeMethods.ReleaseDeviceContext((nint)_window, deviceContext);
        _ = stride;
    }
}
