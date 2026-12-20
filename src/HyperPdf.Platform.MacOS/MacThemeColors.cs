// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Platform;

namespace HyperPdf.Platform.MacOS;

/// <summary>Reads the system's colours as a theme.</summary>
internal static class MacThemeColors
{
    /// <summary>The global preferences domain.</summary>
    private const string GlobalDomain = "kCFPreferencesAnyApplication";

    /// <summary>The accessibility preferences domain.</summary>
    private const string AccessibilityDomain = "com.apple.universalaccess";

    /// <summary>The red share of perceived brightness.</summary>
    private const double RedWeight = 0.299;

    /// <summary>The green share of perceived brightness.</summary>
    private const double GreenWeight = 0.587;

    /// <summary>The blue share of perceived brightness.</summary>
    private const double BlueWeight = 0.114;

    /// <summary>The largest channel value.</summary>
    private const double FullScale = 255;

    /// <summary>The luminance above which text on the accent is dark.</summary>
    private const double LightAccent = 0.6;

    /// <summary>The red channel shift.</summary>
    private const int RedShift = 16;

    /// <summary>The green channel shift.</summary>
    private const int GreenShift = 8;

    /// <summary>A byte mask.</summary>
    private const uint ByteMask = 0xFF;

    /// <summary>The default blue accent of macOS.</summary>
    private const uint DefaultAccent = 0x007AFF;

    /// <summary>The accent colours by their <c>AppleAccentColor</c> number.</summary>
    private static readonly Dictionary<long, uint> Accents = new() { [-1] = 0x8C8C8C, [0] = 0xFF5257, [1] = 0xF7821B, [2] = 0xFFC600, [3] = 0x62BA46, [4] = 0x007AFF, [5] = 0xA550A7, [6] = 0xF74F9E };

    /// <summary>The dark appearance colours of macOS.</summary>
    private static readonly DesktopPalette DarkPalette = new()
    {
        SchemeName = "macOS dark",
        IsDark = true,
        WindowBackground = 0x1E1E1E,
        WindowForeground = 0xDFDFDF,
        ViewBackground = 0x282828,
        ViewForeground = 0xDFDFDF,
        ButtonBackground = 0x3A3A3A,
        ButtonForeground = 0xDFDFDF,
        HeaderBackground = 0x2D2D2D,
        InactiveForeground = 0x8C8C8C,
    };

    /// <summary>The light appearance colours of macOS.</summary>
    private static readonly DesktopPalette LightPalette = new()
    {
        SchemeName = "macOS light",
        WindowBackground = 0xECECEC,
        WindowForeground = 0x262626,
        ViewBackground = 0xFFFFFF,
        ViewForeground = 0x262626,
        ButtonBackground = 0xFFFFFF,
        ButtonForeground = 0x262626,
        HeaderBackground = 0xE8E8E8,
        InactiveForeground = 0x808080,
    };

    /// <summary>Builds the palette.</summary>
    /// <param name="dark">Whether the appearance is dark.</param>
    /// <param name="accent">The <c>AppleAccentColor</c> number, or <see langword="null"/> for the default blue.</param>
    /// <param name="reduceMotion">Whether Reduce Motion is on.</param>
    /// <returns>The palette.</returns>
    internal static DesktopPalette Build(bool dark, long? accent, bool reduceMotion)
    {
        var colour = accent is { } number && Accents.TryGetValue(number, out var found) ? found : DefaultAccent;
        return (dark ? DarkPalette : LightPalette) with
        {
            Accent = colour,
            AccentForeground = Luminance(colour) > LightAccent ? 0x000000U : 0xFFFFFFU,
            AnimationDurationFactor = reduceMotion ? 0 : 1,
        };
    }

    /// <summary>Gets a colour's relative brightness.</summary>
    /// <param name="rgb">The colour as 0xRRGGBB.</param>
    /// <returns>From 0 (black) to 1 (white).</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    internal static double Luminance(uint rgb) =>
        ((RedWeight * ((rgb >> RedShift) & ByteMask)) + (GreenWeight * ((rgb >> GreenShift) & ByteMask)) + (BlueWeight * (rgb & ByteMask))) / FullScale;

    /// <summary>Reads the current settings.</summary>
    /// <returns>The palette.</returns>
    internal static DesktopPalette Read()
    {
        var dark = Foundation.ReadPreference("AppleInterfaceStyle", GlobalDomain) is string style && style.Equals("Dark", StringComparison.OrdinalIgnoreCase);
        var accent = Foundation.ReadPreference("AppleAccentColor", GlobalDomain) as long?;
        var reduceMotion = Foundation.ReadPreference("reduceMotion", AccessibilityDomain) is true or 1L;
        return Build(dark, accent, reduceMotion);
    }
}
