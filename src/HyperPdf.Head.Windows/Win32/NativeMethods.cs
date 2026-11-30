// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;

namespace HyperPdf.Head.Windows.Win32;

/// <summary>Source generated entry points of user32, gdi32 and kernel32 for the window head.</summary>
internal static unsafe partial class NativeMethods
{
    /// <summary>The user32 library.</summary>
    private const string User32 = "user32";

    /// <summary>The gdi32 library.</summary>
    private const string Gdi32 = "gdi32";

    /// <summary>The kernel32 library.</summary>
    private const string Kernel32 = "kernel32";

    /// <summary>The shell library.</summary>
    private const string Shell32 = "shell32";

    /// <summary>Native <c>GetKeyState</c>.</summary>
    /// <param name="key">The virtual key code.</param>
    /// <returns>The key state, with the top bit set when the key is down.</returns>
    [LibraryImport(User32, EntryPoint = "GetKeyState")]
    internal static partial short GetKeyState(int key);

    /// <summary>Native <c>GetModuleHandleW</c>.</summary>
    /// <param name="name">The module name, or null for the executable.</param>
    /// <returns>The module handle.</returns>
    [LibraryImport(Kernel32, EntryPoint = "GetModuleHandleW", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial nint GetModuleHandle(string? name);

    /// <summary>Native <c>RegisterClassExW</c>.</summary>
    /// <param name="windowClass">The WNDCLASSEXW.</param>
    /// <returns>The class atom, or 0 on failure.</returns>
    [LibraryImport(User32, EntryPoint = "RegisterClassExW")]
    internal static partial ushort RegisterClass(byte* windowClass);

    /// <summary>Native <c>CreateWindowExW</c>.</summary>
    /// <param name="exStyle">The extended style.</param>
    /// <param name="className">The class name.</param>
    /// <param name="title">The title.</param>
    /// <param name="style">The style.</param>
    /// <param name="x">The left edge.</param>
    /// <param name="y">The top edge.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <param name="parent">The parent window.</param>
    /// <param name="menu">The menu.</param>
    /// <param name="instance">The module handle.</param>
    /// <param name="parameter">A value handed to the window procedure at creation.</param>
    /// <returns>The window handle, or 0 on failure.</returns>
    [LibraryImport(User32, EntryPoint = "CreateWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial nint CreateWindow(uint exStyle, string className, string title, uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);

    /// <summary>Native <c>DestroyWindow</c>.</summary>
    /// <param name="window">The window.</param>
    /// <returns>Nonzero on success.</returns>
    [LibraryImport(User32, EntryPoint = "DestroyWindow")]
    internal static partial int DestroyWindow(nint window);

    /// <summary>Native <c>ShowWindow</c>.</summary>
    /// <param name="window">The window.</param>
    /// <param name="command">The show command.</param>
    /// <returns>Nonzero when it was shown before.</returns>
    [LibraryImport(User32, EntryPoint = "ShowWindow")]
    internal static partial int ShowWindow(nint window, int command);

    /// <summary>Native <c>SetWindowTextW</c>.</summary>
    /// <param name="window">The window.</param>
    /// <param name="title">The title.</param>
    /// <returns>Nonzero on success.</returns>
    [LibraryImport(User32, EntryPoint = "SetWindowTextW", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int SetWindowText(nint window, string title);

    /// <summary>Native <c>DefWindowProcW</c>.</summary>
    /// <param name="window">The window.</param>
    /// <param name="message">The message.</param>
    /// <param name="primary">The first parameter.</param>
    /// <param name="secondary">The second parameter.</param>
    /// <returns>The result.</returns>
    [LibraryImport(User32, EntryPoint = "DefWindowProcW")]
    internal static partial nint DefWindowProc(nint window, uint message, nuint primary, nint secondary);

    /// <summary>Native <c>PeekMessageW</c>.</summary>
    /// <param name="message">Receives the MSG.</param>
    /// <param name="window">The window, or 0 for any of the thread.</param>
    /// <param name="min">The first message.</param>
    /// <param name="max">The last message.</param>
    /// <param name="remove">1 to remove the message.</param>
    /// <returns>Nonzero when a message was available.</returns>
    [LibraryImport(User32, EntryPoint = "PeekMessageW")]
    internal static partial int PeekMessage(byte* message, nint window, uint min, uint max, uint remove);

    /// <summary>Native <c>MsgWaitForMultipleObjectsEx</c> with no handles, to wait for a message.</summary>
    /// <param name="count">The handle count, 0.</param>
    /// <param name="handles">The handles, null.</param>
    /// <param name="milliseconds">The longest wait.</param>
    /// <param name="wakeMask">The message kinds that wake the wait.</param>
    /// <param name="flags">The flags.</param>
    /// <returns>The wait result.</returns>
    [LibraryImport(User32, EntryPoint = "MsgWaitForMultipleObjectsEx")]
    internal static partial uint WaitForMessage(uint count, nint* handles, uint milliseconds, uint wakeMask, uint flags);

    /// <summary>Native <c>TranslateMessage</c>.</summary>
    /// <param name="message">The MSG.</param>
    /// <returns>Nonzero when translated.</returns>
    [LibraryImport(User32, EntryPoint = "TranslateMessage")]
    internal static partial int TranslateMessage(byte* message);

    /// <summary>Native <c>DispatchMessageW</c>.</summary>
    /// <param name="message">The MSG.</param>
    /// <returns>The window procedure result.</returns>
    [LibraryImport(User32, EntryPoint = "DispatchMessageW")]
    internal static partial nint DispatchMessage(byte* message);

    /// <summary>Native <c>SetWindowLongPtrW</c>.</summary>
    /// <param name="window">The window.</param>
    /// <param name="index">The slot, -21 for user data.</param>
    /// <param name="value">The value.</param>
    /// <returns>The old value.</returns>
    [LibraryImport(User32, EntryPoint = "SetWindowLongPtrW")]
    internal static partial nint SetWindowLongPtr(nint window, int index, nint value);

    /// <summary>Native <c>GetWindowLongPtrW</c>.</summary>
    /// <param name="window">The window.</param>
    /// <param name="index">The slot.</param>
    /// <returns>The value.</returns>
    [LibraryImport(User32, EntryPoint = "GetWindowLongPtrW")]
    internal static partial nint GetWindowLongPtr(nint window, int index);

    /// <summary>Native <c>LoadCursorW</c>.</summary>
    /// <param name="instance">The module, 0 for system cursors.</param>
    /// <param name="cursor">The system cursor id.</param>
    /// <returns>The cursor.</returns>
    [LibraryImport(User32, EntryPoint = "LoadCursorW")]
    internal static partial nint LoadCursor(nint instance, nint cursor);

    /// <summary>Native <c>SetCursor</c>.</summary>
    /// <param name="cursor">The cursor.</param>
    /// <returns>The previous cursor.</returns>
    [LibraryImport(User32, EntryPoint = "SetCursor")]
    internal static partial nint SetCursor(nint cursor);

    /// <summary>Native <c>ClientToScreen</c>.</summary>
    /// <param name="window">The window.</param>
    /// <param name="point">A POINT in client pixels on entry and in screen pixels on return.</param>
    /// <returns>Nonzero on success.</returns>
    [LibraryImport(User32, EntryPoint = "ClientToScreen")]
    internal static partial int ClientToScreen(nint window, int* point);

    /// <summary>Requests a client-area pointer leave notification.</summary>
    /// <param name="request">The tracking request.</param>
    /// <returns>Nonzero when tracking started.</returns>
    [LibraryImport(User32)]
    internal static partial int TrackMouseEvent(TrackMouseRequest* request);

    /// <summary>Native <c>GetClientRect</c>.</summary>
    /// <param name="window">The window.</param>
    /// <param name="rect">Receives left, top, right, bottom as four ints.</param>
    /// <returns>Nonzero on success.</returns>
    [LibraryImport(User32, EntryPoint = "GetClientRect")]
    internal static partial int GetClientRect(nint window, int* rect);

    /// <summary>Native <c>GetDC</c>.</summary>
    /// <param name="window">The window.</param>
    /// <returns>The device context.</returns>
    [LibraryImport(User32, EntryPoint = "GetDC")]
    internal static partial nint GetDeviceContext(nint window);

    /// <summary>Native <c>ReleaseDC</c>.</summary>
    /// <param name="window">The window.</param>
    /// <param name="deviceContext">The device context.</param>
    /// <returns>1 when released.</returns>
    [LibraryImport(User32, EntryPoint = "ReleaseDC")]
    internal static partial int ReleaseDeviceContext(nint window, nint deviceContext);

    /// <summary>Native <c>InvalidateRect</c>, which may be called from any thread.</summary>
    /// <param name="window">The window.</param>
    /// <param name="rect">The area, or null for all.</param>
    /// <param name="erase">Nonzero to erase the background first.</param>
    /// <returns>Nonzero on success.</returns>
    [LibraryImport(User32, EntryPoint = "InvalidateRect")]
    internal static partial int InvalidateRect(nint window, int* rect, int erase);

    /// <summary>Native <c>PostMessageW</c>, which may be called from any thread.</summary>
    /// <param name="window">The window.</param>
    /// <param name="message">The message number.</param>
    /// <param name="primary">The first parameter.</param>
    /// <param name="secondary">The second parameter.</param>
    /// <returns>Nonzero on success.</returns>
    [LibraryImport(User32, EntryPoint = "PostMessageW")]
    internal static partial int PostMessage(nint window, uint message, nuint primary, nint secondary);

    /// <summary>Native <c>ValidateRect</c>.</summary>
    /// <param name="window">The window.</param>
    /// <param name="rect">The area, or null for all.</param>
    /// <returns>Nonzero on success.</returns>
    [LibraryImport(User32, EntryPoint = "ValidateRect")]
    internal static partial int ValidateRect(nint window, int* rect);

    /// <summary>Native <c>SetDIBitsToDevice</c>.</summary>
    /// <param name="deviceContext">The device context.</param>
    /// <param name="x">The destination left edge.</param>
    /// <param name="y">The destination top edge.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <param name="sourceX">The source left edge.</param>
    /// <param name="sourceY">The source top edge.</param>
    /// <param name="startScan">The first scan line.</param>
    /// <param name="scanLines">The number of scan lines.</param>
    /// <param name="bits">The pixels.</param>
    /// <param name="info">The BITMAPINFO.</param>
    /// <param name="usage">0 for RGB colours.</param>
    /// <returns>The scan lines copied.</returns>
    [LibraryImport(Gdi32, EntryPoint = "SetDIBitsToDevice")]
    internal static partial int SetDIBitsToDevice(
        nint deviceContext,
        int x,
        int y,
        uint width,
        uint height,
        int sourceX,
        int sourceY,
        uint startScan,
        uint scanLines,
        byte* bits,
        byte* info,
        uint usage);

    /// <summary>Native <c>SetProcessDpiAwarenessContext</c>.</summary>
    /// <param name="context">The awareness context.</param>
    /// <returns>Nonzero on success, 0 when the process already has a setting.</returns>
    [LibraryImport(User32, EntryPoint = "SetProcessDpiAwarenessContext")]
    internal static partial int SetProcessDpiAwarenessContext(nint context);

    /// <summary>Native <c>DragAcceptFiles</c>.</summary>
    /// <param name="window">The window.</param>
    /// <param name="accept">Nonzero to accept files dropped on the window.</param>
    [LibraryImport(Shell32, EntryPoint = "DragAcceptFiles")]
    internal static partial void DragAcceptFiles(nint window, int accept);

    /// <summary>Native <c>DragQueryFileW</c>.</summary>
    /// <param name="drop">The drop handle from the message.</param>
    /// <param name="index">The file, or 0xFFFFFFFF to count them.</param>
    /// <param name="name">Receives the path as UTF-16, or null to ask for its length.</param>
    /// <param name="size">The room in <paramref name="name"/>, in characters.</param>
    /// <returns>The number of files, the length of a path, or the characters copied.</returns>
    [LibraryImport(Shell32, EntryPoint = "DragQueryFileW")]
    internal static partial uint DragQueryFile(nint drop, uint index, char* name, uint size);

    /// <summary>Native <c>DragFinish</c>.</summary>
    /// <param name="drop">The drop handle from the message.</param>
    [LibraryImport(Shell32, EntryPoint = "DragFinish")]
    internal static partial void DragFinish(nint drop);

    /// <summary>Native <c>SetForegroundWindow</c>.</summary>
    /// <param name="window">The window.</param>
    /// <returns>Nonzero when the window was brought to the front.</returns>
    [LibraryImport(User32, EntryPoint = "SetForegroundWindow")]
    internal static partial int SetForegroundWindow(nint window);

    /// <summary>Native <c>IsIconic</c>.</summary>
    /// <param name="window">The window.</param>
    /// <returns>Nonzero when the window is minimised.</returns>
    [LibraryImport(User32, EntryPoint = "IsIconic")]
    internal static partial int IsIconic(nint window);

    /// <summary>Native <c>IsZoomed</c>.</summary>
    /// <param name="window">The window.</param>
    /// <returns>Nonzero when the window is maximised.</returns>
    [LibraryImport(User32, EntryPoint = "IsZoomed")]
    internal static partial int IsZoomed(nint window);

    /// <summary>Native <c>GetWindowRect</c>.</summary>
    /// <param name="window">The window.</param>
    /// <param name="rect">Receives left, top, right and bottom, as four ints.</param>
    /// <returns>Nonzero on success.</returns>
    [LibraryImport(User32, EntryPoint = "GetWindowRect")]
    internal static partial int GetWindowRect(nint window, int* rect);

    /// <summary>Native <c>MonitorFromWindow</c>.</summary>
    /// <param name="window">The window.</param>
    /// <param name="flags">What to do when the window is on no monitor.</param>
    /// <returns>The monitor the window is mostly on.</returns>
    [LibraryImport(User32, EntryPoint = "MonitorFromWindow")]
    internal static partial nint MonitorFromWindow(nint window, uint flags);

    /// <summary>Native <c>GetMonitorInfoW</c>.</summary>
    /// <param name="monitor">The monitor.</param>
    /// <param name="info">A <c>MONITORINFO</c> whose size is filled in, and which receives the screen's rectangle.</param>
    /// <returns>Nonzero on success.</returns>
    [LibraryImport(User32, EntryPoint = "GetMonitorInfoW")]
    internal static partial int GetMonitorInfo(nint monitor, byte* info);

    /// <summary>Native <c>GetDpiForWindow</c>.</summary>
    /// <param name="window">The window.</param>
    /// <returns>The dots per inch of the display the window is on, or 0 on failure.</returns>
    [LibraryImport(User32, EntryPoint = "GetDpiForWindow")]
    internal static partial uint GetDpiForWindow(nint window);

    /// <summary>Native <c>SetWindowPos</c>.</summary>
    /// <param name="window">The window.</param>
    /// <param name="insertAfter">The window to place it behind, ignored with SWP_NOZORDER.</param>
    /// <param name="x">The left edge on the screen.</param>
    /// <param name="y">The top edge on the screen.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <param name="flags">The sizing and positioning flags.</param>
    /// <returns>Nonzero on success.</returns>
    [LibraryImport(User32, EntryPoint = "SetWindowPos")]
    internal static partial int SetWindowPos(nint window, nint insertAfter, int x, int y, int width, int height, uint flags);

    /// <summary>Native <c>OpenClipboard</c>.</summary>
    /// <param name="window">The window that owns the clipboard while it is open.</param>
    /// <returns>Nonzero on success, 0 when another application holds the clipboard.</returns>
    [LibraryImport(User32, EntryPoint = "OpenClipboard")]
    internal static partial int OpenClipboard(nint window);

    /// <summary>Native <c>EmptyClipboard</c>.</summary>
    /// <returns>Nonzero on success.</returns>
    [LibraryImport(User32, EntryPoint = "EmptyClipboard")]
    internal static partial int EmptyClipboard();

    /// <summary>Native <c>SetClipboardData</c>.</summary>
    /// <param name="format">The clipboard format.</param>
    /// <param name="memory">The movable global memory holding the data, which the system owns after a successful call.</param>
    /// <returns>The data handle, or 0 on failure.</returns>
    [LibraryImport(User32, EntryPoint = "SetClipboardData")]
    internal static partial nint SetClipboardData(uint format, nint memory);

    /// <summary>Native <c>GetClipboardData</c>.</summary>
    /// <param name="format">The clipboard format.</param>
    /// <returns>The memory handle of the data, owned by the clipboard, or 0 when it has none in that format.</returns>
    [LibraryImport(User32, EntryPoint = "GetClipboardData")]
    internal static partial nint GetClipboardData(uint format);

    /// <summary>Native <c>CloseClipboard</c>.</summary>
    /// <returns>Nonzero on success.</returns>
    [LibraryImport(User32, EntryPoint = "CloseClipboard")]
    internal static partial int CloseClipboard();

    /// <summary>Native <c>GlobalAlloc</c>.</summary>
    /// <param name="flags">How the memory is allocated.</param>
    /// <param name="bytes">The bytes wanted.</param>
    /// <returns>The memory handle, or 0 on failure.</returns>
    [LibraryImport(Kernel32, EntryPoint = "GlobalAlloc")]
    internal static partial nint GlobalAlloc(uint flags, nuint bytes);

    /// <summary>Native <c>GlobalLock</c>.</summary>
    /// <param name="memory">The memory handle.</param>
    /// <returns>A pointer to the memory, or null on failure.</returns>
    [LibraryImport(Kernel32, EntryPoint = "GlobalLock")]
    internal static partial byte* GlobalLock(nint memory);

    /// <summary>Native <c>GlobalUnlock</c>.</summary>
    /// <param name="memory">The memory handle.</param>
    /// <returns>Nonzero while the memory is still locked.</returns>
    [LibraryImport(Kernel32, EntryPoint = "GlobalUnlock")]
    internal static partial int GlobalUnlock(nint memory);

    /// <summary>Native <c>GlobalFree</c>.</summary>
    /// <param name="memory">The memory handle.</param>
    /// <returns>0 on success.</returns>
    [LibraryImport(Kernel32, EntryPoint = "GlobalFree")]
    internal static partial nint GlobalFree(nint memory);
}
