// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Theming;
using HyperPresentation.Controls.Hosting;
using HyperPresentation.Controls.Theming;

namespace HyperPdf.Desktop;

/// <summary>Gives the window the colours, text size and motion the comfort settings resolve to.</summary>
public static class WindowThemes
{
    /// <summary>The alpha of a solid colour.</summary>
    private const uint Opaque = 0xFF000000U;

    /// <summary>Gets window options that show a theme, keeping the title the window shows now.</summary>
    /// <param name="start">The options the window opened with.</param>
    /// <param name="theme">The theme.</param>
    /// <param name="title">The window's title now.</param>
    /// <returns>The options.</returns>
    public static UiWindowOptions Restyled(UiWindowOptions start, ResolvedTheme theme, string title)
    {
        ArgumentNullException.ThrowIfNull(start);
        ArgumentNullException.ThrowIfNull(theme);
        return start with
        {
            Title = title,
            Palette = ToPalette(theme.Scheme),
            TextPoints = theme.FontSizePoints ?? start.TextPoints,
            ReduceMotion = theme.ReduceMotion,
        };
    }

    /// <summary>Gets the control colours of a colour scheme.</summary>
    /// <param name="scheme">The scheme.</param>
    /// <returns>The palette.</returns>
    public static ControlPalette ToPalette(ColorScheme scheme)
    {
        ArgumentNullException.ThrowIfNull(scheme);
        var basis = SoftPalettes.For(scheme.IsDark);
        return basis with
        {
            Name = scheme.Name,
            Window = Tinted(basis.Window, scheme, scheme.Window),
            Button = Tinted(basis.Button, scheme, scheme.Header),
            View = Tinted(basis.View, scheme, scheme.View),
            Header = Tinted(basis.Header, scheme, scheme.Header),
            Tooltip = Tinted(basis.Tooltip, scheme, scheme.Header),
            Tones = Tones(scheme.Tints),
            Selection = basis.Selection with { Background = Opaque | scheme.Selection, Foreground = Opaque | scheme.Text },
        };
    }

    /// <summary>Gives the colour of each tone the app's icons are drawn in: ways to move about, things that add, things that change and things that remove.</summary>
    /// <param name="tints">The scheme's icon colours, as 0xRRGGBB.</param>
    /// <returns>The tones.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IconTones Tones(in IconTints tints) => IconTones.Of(
    [
        new("navigation", Opaque | tints.Navigation),
        new("add", Opaque | tints.Add),
        new("edit", Opaque | tints.Edit),
        new("remove", Opaque | tints.Remove),
    ]);

    /// <summary>Puts a scheme's colours on one of the toolkit's colour sets.</summary>
    /// <param name="basis">The set of the matching brightness.</param>
    /// <param name="scheme">The scheme.</param>
    /// <param name="background">The set's background in the scheme, as 0xRRGGBB.</param>
    /// <returns>The set.</returns>
    private static ColorSet Tinted(in ColorSet basis, ColorScheme scheme, uint background) => basis with
    {
        Background = Opaque | background,
        AlternateBackground = Opaque | scheme.Window,
        Foreground = Opaque | scheme.Text,
        InactiveForeground = Opaque | scheme.InactiveText,
        FocusDecoration = Opaque | scheme.Accent,
        HoverDecoration = Opaque | scheme.Accent,
    };
}
