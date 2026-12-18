// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Rendering;
using HyperPdf.Core.Theming;
using HyperPresentation.Controls.Hosting;
using HyperPresentation.Controls.Theming;

namespace HyperPdf.Desktop.Tests;

/// <summary>Tests the colours, text size and motion the window takes from the comfort settings.</summary>
public sealed class WindowThemesTests
{
    /// <summary>The alpha of a solid colour.</summary>
    private const uint Opaque = 0xFF000000U;

    /// <summary>The window width the options ask for.</summary>
    private const int Width = 800;

    /// <summary>The window height the options ask for.</summary>
    private const int Height = 600;

    /// <summary>The text size the theme asks for.</summary>
    private const double LargeText = 18;

    /// <summary>Verifies that every scheme's colours reach the control palette, solid, with its brightness.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ToPalette_EveryScheme_TakesItsColours()
    {
        foreach (var scheme in ColorSchemes.All)
        {
            var palette = WindowThemes.ToPalette(scheme);

            using (Assert.Multiple())
            {
                await Assert.That(palette.IsDark).IsEqualTo(scheme.IsDark);
                await Assert.That(palette.Window.Background).IsEqualTo(Opaque | scheme.Window);
                await Assert.That(palette.View.Background).IsEqualTo(Opaque | scheme.View);
                await Assert.That(palette.Button.Foreground).IsEqualTo(Opaque | scheme.Text);
                await Assert.That(palette.Accent).IsEqualTo(Opaque | scheme.Accent);
                await Assert.That(palette.Selection.Background).IsEqualTo(Opaque | scheme.Selection);
            }
        }
    }

    /// <summary>Verifies that a theme changes the look of the window and keeps the title it shows and its size.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Restyled_KeepsTheTitleAndSize()
    {
        var start = new UiWindowOptions("HyperPDF", Width, Height) { ReduceMotion = false };
        var theme = new ResolvedTheme(ColorSchemes.HighContrast, PageTone.None, null, LargeText, true, true, false);

        var options = WindowThemes.Restyled(start, theme, "letter.pdf - HyperPDF");

        using (Assert.Multiple())
        {
            await Assert.That(options.Title).IsEqualTo("letter.pdf - HyperPDF");
            await Assert.That(options.Width).IsEqualTo(Width);
            await Assert.That(options.Height).IsEqualTo(Height);
            await Assert.That(options.TextPoints).IsEqualTo(LargeText);
            await Assert.That(options.ReduceMotion).IsTrue();
            await Assert.That(options.Palette.Name).IsEqualTo(ColorSchemes.HighContrast.Name);
        }
    }

    /// <summary>Verifies that a theme with no text size leaves the window's own.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Restyled_WithNoTextSize_KeepsTheStartingSize()
    {
        var start = new UiWindowOptions("HyperPDF", Width, Height);
        var theme = new ResolvedTheme(ColorSchemes.Light, PageTone.None, null, null, false, false, false);

        var options = WindowThemes.Restyled(start, theme, start.Title);

        await Assert.That(options.TextPoints).IsEqualTo(start.TextPoints);
        await Assert.That(options.Palette).IsNotEqualTo(SoftPalettes.Dark);
    }
}
