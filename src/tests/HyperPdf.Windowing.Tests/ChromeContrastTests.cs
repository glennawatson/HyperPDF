// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;
using HyperPdf.Core.Theming;
using HyperPdf.Platform.Linux.Kde;
using HyperPdf.Viewer.Chrome;
using HyperPdf.Viewer.Chrome.Forms;
using HyperPdf.Viewer.Text;

namespace HyperPdf.Windowing.Tests;

/// <summary>Checks the visibility of chrome under a KDE palette.</summary>
public sealed class ChromeContrastTests
{
    /// <summary>A dark KDE palette with a muted selection and nearly identical header and view colours.</summary>
    private const string KdePalette = """
        [Colors:Header]
        BackgroundNormal=42,40,38

        [Colors:View]
        BackgroundNormal=46,44,42

        [Colors:Window]
        BackgroundNormal=42,40,38
        ForegroundNormal=210,205,197
        ForegroundInactive=161,155,146
        DecorationFocus=143,168,184

        [Colors:Selection]
        BackgroundNormal=54,66,75
        """;

    /// <summary>The focus colour from the KDE palette.</summary>
    private const uint FocusColor = 0xFF8FA8B8;

    /// <summary>The minimum contrast for a control outline or thumb.</summary>
    private const double ControlContrast = 3;

    /// <summary>The minimum separation between the scroll track and the panel behind it.</summary>
    private const double TrackContrast = 1.5;

    /// <summary>Checks that focus uses KDE's focus colour and borders stand out on both chrome surfaces.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task KdeChromeHasVisibleFocusAndBorders()
    {
        var theme = ChromeTheme.From(ThemeResolver.FromDesktop(KdeGlobalsParser.Parse(KdePalette)!));

        await Assert.That(theme.Accent).IsEqualTo(FocusColor);
        await Assert.That(ColorMath.Contrast(theme.Border, theme.Surface)).IsGreaterThanOrEqualTo(ControlContrast);
        await Assert.That(ColorMath.Contrast(theme.Border, theme.Bar)).IsGreaterThanOrEqualTo(ControlContrast);
    }

    /// <summary>Checks that both the track and the thumb stand out in the rendered frame.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task KdeScrollBarHasVisibleTrackAndThumb()
    {
        const int size = 128;
        const int trackWidth = 8;
        const int trackHeight = 100;
        const int lines = 10;
        const int shown = 2;
        const int firstTrackRow = trackHeight - 1;
        var theme = ChromeTheme.From(ThemeResolver.FromDesktop(KdeGlobalsParser.Parse(KdePalette)!));
        using var window = new HeadlessWindow(size, size);
        using var runs = new TextRuns(window.Backend.Surfaces);
        using var document = new DocumentView(window.Backend.Surfaces, theme, 1);
        var look = new ChromeLook(runs, theme, ChromeMetrics.For(1), static _ => null, static () => null, document);
        var items = new List<ChromeItem>();
        FormLayout.AddScrollBar(items, new(1, 0, trackWidth, trackHeight), 0, shown, lines, look);

        using (var pass = window.Backend.BeginFrame())
        {
            pass.Clear(theme.Surface);
            ChromePainter.Draw(pass, items, look);
        }

        var panel = MemoryMarshal.Cast<byte, uint>(window.Cpu.FramePixels)[0];
        var thumb = MemoryMarshal.Cast<byte, uint>(window.Cpu.FramePixels)[1];
        var track = MemoryMarshal.Cast<byte, uint>(window.Cpu.FramePixels)[(firstTrackRow * size) + 1];
        await Assert.That(ColorMath.Contrast(track, panel)).IsGreaterThanOrEqualTo(TrackContrast);
        await Assert.That(ColorMath.Contrast(thumb, track)).IsGreaterThanOrEqualTo(ControlContrast);
    }
}
