// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Layout;

namespace HyperPdf.Core.Tests.Layout;

/// <summary>Tests for <see cref="ZoomCalculator"/>.</summary>
public sealed class ZoomCalculatorTests
{
    /// <summary>Verifies zoom steps move monotonically and clamp.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ZoomStepsAreMonotonic()
    {
        const double start = 1.0;

        await Assert.That(ZoomCalculator.ZoomIn(start)).IsGreaterThan(start);
        await Assert.That(ZoomCalculator.ZoomOut(start)).IsLessThan(start);
        await Assert.That(ZoomCalculator.ZoomIn(ZoomCalculator.MaxZoom)).IsEqualTo(ZoomCalculator.MaxZoom);
        await Assert.That(ZoomCalculator.ZoomOut(ZoomCalculator.MinZoom)).IsEqualTo(ZoomCalculator.MinZoom);
    }
}
