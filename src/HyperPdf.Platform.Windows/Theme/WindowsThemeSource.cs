// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Platform;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Advanced;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Platform.Windows.Theme;

/// <summary>
/// Follows Windows' light or dark app mode, accent colour, high contrast, animation and caret blink settings, and
/// publishes them again whenever the personalisation settings change.
/// </summary>
[DebuggerDisplay("WindowsThemeSource: Windows colours")]
public sealed class WindowsThemeSource : IDesktopThemeSource
{
    /// <summary>The Windows interface font.</summary>
    internal const string FontFamily = "Segoe UI";

    /// <summary>The Windows interface font size in points.</summary>
    internal const double FontSizePoints = 9;

    /// <summary>Initializes a new instance of the <see cref="WindowsThemeSource"/> class.</summary>
    public WindowsThemeSource() =>
        Palette = new(Signal.Defer(static () => WindowsThemeColors.WatchChanges().Select(static _ => WindowsThemeColors.Read()).StartWith(WindowsThemeColors.Read()).DistinctUntilChanged()));

    /// <inheritdoc/>
    public AsObservableSignal<DesktopPalette?> Palette { get; }
}
