// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPresentation.Core.Input;
using HyperPresentation.Rendering.Cpu;
using HyperPresentation.Windowing.Accessibility;
using HyperPresentation.Windowing.Rendering;
using HyperPresentation.Windowing.Windows;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Advanced;

namespace HyperPdf.Desktop.Tests;

/// <summary>A window on no screen: it has the size and state a test gives it, and remembers being brought to the front.</summary>
[DebuggerDisplay("StillWindow: {ClientSize}")]
internal sealed class StillWindow : IPlatformWindow
{
    /// <summary>The backend.</summary>
    private readonly CpuRenderBackend _backend = new(static (_, _, _) => { });

    /// <inheritdoc/>
    public SurfaceSize ClientSize { get; set; }

    /// <inheritdoc/>
    public bool IsMaximized { get; set; }

    /// <inheritdoc/>
    public ScreenPoint ScreenOrigin => default;

    /// <inheritdoc/>
    public long NativeHandle => 0;

    /// <inheritdoc/>
    public double Scale { get; set; } = 1;

    /// <inheritdoc/>
    public PlatformTraits Traits { get; } = new(InputConventions.Kde, RenderBackendKind.Cpu);

    /// <inheritdoc/>
    public IRenderBackend Backend => _backend;

    /// <inheritdoc/>
    public IAccessibilityBridge Accessibility => throw new NotSupportedException("No test reads the window aloud.");

    /// <inheritdoc/>
    public IObservable<RxVoid> Exposed => ImmutableNeverSignal<RxVoid>.Instance;

    /// <inheritdoc/>
    public IObservable<SurfaceSize> Resized => ImmutableNeverSignal<SurfaceSize>.Instance;

    /// <inheritdoc/>
    public IObservable<RxVoid> CloseRequested => ImmutableNeverSignal<RxVoid>.Instance;

    /// <inheritdoc/>
    public IObservable<WindowStates> StateChanged => ImmutableNeverSignal<WindowStates>.Instance;

    /// <inheritdoc/>
    public IObservable<SurfaceSize> Reconnected => ImmutableNeverSignal<SurfaceSize>.Instance;

    /// <inheritdoc/>
    public IObservable<RxVoid> DisplaysChanged => ImmutableNeverSignal<RxVoid>.Instance;

    /// <inheritdoc/>
    public IObservable<KeyInput> KeyDown => ImmutableNeverSignal<KeyInput>.Instance;

    /// <inheritdoc/>
    public IObservable<KeyInput> KeyUp => ImmutableNeverSignal<KeyInput>.Instance;

    /// <inheritdoc/>
    public IObservable<TypedCharacter> TextInput => ImmutableNeverSignal<TypedCharacter>.Instance;

    /// <inheritdoc/>
    public IObservable<PointerInput> PointerDown => ImmutableNeverSignal<PointerInput>.Instance;

    /// <inheritdoc/>
    public IObservable<PointerInput> PointerUp => ImmutableNeverSignal<PointerInput>.Instance;

    /// <inheritdoc/>
    public IObservable<PointerInput> PointerMoved => ImmutableNeverSignal<PointerInput>.Instance;

    /// <inheritdoc/>
    public IObservable<PointerInput> PointerCancelled => ImmutableNeverSignal<PointerInput>.Instance;

    /// <inheritdoc/>
    public IObservable<RxVoid> PointerLeft => ImmutableNeverSignal<RxVoid>.Instance;

    /// <inheritdoc/>
    public IObservable<ScrollInput> Scrolled => ImmutableNeverSignal<ScrollInput>.Instance;

    /// <inheritdoc/>
    public IObservable<SurroundingDeletion> SurroundingDeleted => ImmutableNeverSignal<SurroundingDeletion>.Instance;

    /// <inheritdoc/>
    public IObservable<SurroundingSelection> SurroundingSelected => ImmutableNeverSignal<SurroundingSelection>.Instance;

    /// <summary>Gets the tokens the window was brought to the front with.</summary>
    internal List<string> Raised { get; } = [];

    /// <inheritdoc/>
    public void Raise(string activationToken) => Raised.Add(activationToken);

    /// <inheritdoc/>
    public void SetTitle(string title)
    {
        // No title bar.
    }

    /// <inheritdoc/>
    public void SetFullScreen(bool on)
    {
        // No screen.
    }

    /// <inheritdoc/>
    public void SetCursor(PointerCursor cursor)
    {
        // No pointer.
    }

    /// <inheritdoc/>
    public void SetClipboardText(string text)
    {
        // No clipboard.
    }

    /// <inheritdoc/>
    public string? GetClipboardText() => null;

    /// <inheritdoc/>
    public void RequestFrame()
    {
        // Nothing is drawn.
    }

    /// <inheritdoc/>
    public void Wake()
    {
        // Nothing waits.
    }

    /// <inheritdoc/>
    public void PumpEvents(int timeoutMilliseconds)
    {
        // No events.
    }

    /// <inheritdoc/>
    public void Show()
    {
        // No screen.
    }

    /// <inheritdoc/>
    public void Close()
    {
        // Nothing to close.
    }

    /// <inheritdoc/>
    public void Dispose() => _backend.Dispose();
}
