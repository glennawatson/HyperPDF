// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Viewer.Chrome;

namespace HyperPdf.Windowing.Tests;

/// <summary>Checks how the window's controls grow with a display's scale.</summary>
public sealed class ChromeMetricsScaleTests
{
    /// <summary>The scale of a display at twice the usual size.</summary>
    private const double Double = 2;

    /// <summary>The window's controls take twice the pixels on a display at twice the scale, so they stay the same size on screen.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ControlsGrowWithTheScale()
    {
        var plain = ChromeMetrics.For(1);
        var scaled = ChromeMetrics.For(Double);

        await Assert.That(scaled.ToolbarHeight).IsEqualTo(plain.ToolbarHeight * (int)Double);
        await Assert.That(scaled.TextSize).IsEqualTo(plain.TextSize * (int)Double);
        await Assert.That(scaled.RowHeight).IsEqualTo(plain.RowHeight * (int)Double);
    }
}
