// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Theming;
using HyperPdf.Viewer.Icons;

namespace HyperPdf.Viewer.Chrome;

/// <summary>The colours of the window's controls, as ARGB.</summary>
/// <param name="Bar">The background of the tab strip, toolbar and status bar.</param>
/// <param name="Surface">The background of the tab shown, of menus, dialogs and text boxes.</param>
/// <param name="Text">The text colour.</param>
/// <param name="Faded">The text colour of a control that cannot be pressed.</param>
/// <param name="Border">The colour of borders and separator lines.</param>
/// <param name="Accent">The colour that marks the chosen control.</param>
/// <param name="Hover">The wash drawn over a control under the pointer.</param>
/// <param name="Scrim">The wash drawn over the window behind a dialog.</param>
[DebuggerDisplay("ChromeTheme: bar {Bar}")]
public readonly record struct ChromeTheme(uint Bar, uint Surface, uint Text, uint Faded, uint Border, uint Accent, uint Hover, uint Scrim)
{
    /// <summary>The alpha of an opaque colour.</summary>
    private const uint Opaque = 0xFF000000;

    /// <summary>The colour channels of a colour.</summary>
    private const uint ColorMask = 0x00FFFFFF;

    /// <summary>The alpha of the hover wash, light enough to keep the text contrast.</summary>
    private const uint HoverAlpha = 0x30000000;

    /// <summary>The scrim: a see-through black that dims the window without hiding it.</summary>
    private const uint ScrimColor = 0x66000000;

    /// <summary>The contrast needed for outlines, focus marks and icons.</summary>
    private const double ControlContrast = 3;

    /// <summary>The contrast needed for labels.</summary>
    private const double TextContrast = 4.5;

    /// <summary>The amount of ink in a recessed track or a strengthened outline.</summary>
    private const double InkMix = 0.25;

    /// <summary>Gets the colours of icons by what their action does, as 0xRRGGBB. A colour of zero stands for the text colour.</summary>
    public IconTints Tints { get; init; }

    /// <summary>Gets the opaque theme background for a button under the pointer.</summary>
    internal uint ButtonHover { get; init; }

    /// <summary>Gets the scrollbar track colour.</summary>
    internal uint ScrollTrack { get; init; }

    /// <summary>Gets the scrollbar thumb colour.</summary>
    internal uint ScrollThumb { get; init; }

    /// <summary>Gets a value indicating whether package controls use the dark palette.</summary>
    internal bool IsDark { get; init; }

    /// <summary>Makes the colours of a colour scheme.</summary>
    /// <param name="scheme">The scheme.</param>
    /// <returns>The colours.</returns>
    public static ChromeTheme From(ColorScheme scheme)
    {
        ArgumentNullException.ThrowIfNull(scheme);
        var text = scheme.Text;
        if (ContrastOnChrome(text, scheme) < TextContrast)
        {
            text = ContrastOnChrome(0, scheme) > ContrastOnChrome(ColorMask, scheme) ? 0 : ColorMask;
        }

        var hover = ColorMath.Contrast(text, scheme.Selection) >= TextContrast ? scheme.Selection : scheme.View;
        var border = OutlineOf(scheme, hover, text);
        var accent = ControlInk(scheme.Accent, scheme, hover, text);
        var track = ColorMath.Mix(text, scheme.View, InkMix);
        var thumb = text;
        if (ColorMath.Contrast(thumb, track) < ControlContrast)
        {
            thumb = ColorMath.Contrast(0, track) > ColorMath.Contrast(ColorMask, track) ? 0 : ColorMask;
        }

        return new(
            Opaque | (scheme.Header & ColorMask),
            Opaque | (scheme.View & ColorMask),
            Opaque | (text & ColorMask),
            Opaque | (ControlInk(scheme.InactiveText, scheme, hover, text) & ColorMask),
            Opaque | (border & ColorMask),
            Opaque | (accent & ColorMask),
            HoverAlpha | (accent & ColorMask),
            ScrimColor)
        {
            Tints = new(
                ControlInk(scheme.Tints.Navigation, scheme, hover, 0),
                ControlInk(scheme.Tints.Add, scheme, hover, 0),
                ControlInk(scheme.Tints.Edit, scheme, hover, 0),
                ControlInk(scheme.Tints.Remove, scheme, hover, 0)),
            ButtonHover = Opaque | (hover & ColorMask),
            ScrollTrack = Opaque | track,
            ScrollThumb = Opaque | thumb,
            IsDark = scheme.IsDark,
        };
    }

    /// <summary>Gets the colour an icon is drawn in.</summary>
    /// <param name="tone">The kind of action the icon stands for.</param>
    /// <returns>The colour as ARGB: the tint of the tone, or the text colour for a plain icon or a theme with no tints.</returns>
    public uint IconColor(IconTone tone)
    {
        var tint = tone switch
        {
            IconTone.Navigation => Tints.Navigation,
            IconTone.Add => Tints.Add,
            IconTone.Edit => Tints.Edit,
            IconTone.Remove => Tints.Remove,
            _ => 0U,
        };
        return tint == 0 ? Text : Opaque | (tint & ColorMask);
    }

    /// <summary>Gets the lower contrast against the two chrome surfaces.</summary>
    /// <param name="ink">The foreground colour.</param>
    /// <param name="scheme">The surface colours.</param>
    /// <returns>The lower ratio.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static double ContrastOnChrome(uint ink, ColorScheme scheme) =>
        Math.Min(ColorMath.Contrast(ink, scheme.Header), ColorMath.Contrast(ink, scheme.View));

    /// <summary>Keeps a control colour only if it shows on the bars, dialogs and highlighted buttons.</summary>
    /// <param name="ink">The preferred colour.</param>
    /// <param name="scheme">The surface colours.</param>
    /// <param name="hover">The highlighted button fill.</param>
    /// <param name="fallback">The alternative colour.</param>
    /// <returns>The control colour.</returns>
    private static uint ControlInk(uint ink, ColorScheme scheme, uint hover, uint fallback) =>
        ContrastOnChrome(ink, scheme) >= ControlContrast && ColorMath.Contrast(ink, hover) >= ControlContrast ? ink : fallback;

    /// <summary>Strengthens a faint border without making every outline as bright as text.</summary>
    /// <param name="scheme">The preferred colours.</param>
    /// <param name="hover">The highlighted button fill.</param>
    /// <param name="text">The readable text colour.</param>
    /// <returns>The border colour.</returns>
    private static uint OutlineOf(ColorScheme scheme, uint hover, uint text)
    {
        var stronger = ControlInk(ColorMath.Mix(text, scheme.Border, InkMix), scheme, hover, text);
        return ControlInk(scheme.Border, scheme, hover, stronger);
    }
}
