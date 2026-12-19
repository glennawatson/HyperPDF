// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Geometry;

namespace HyperPdf.Core.Tests.Layout;

/// <summary>Rectangles on a page.</summary>
public sealed class PageRectTests
{
    /// <summary>Verifies every edge moves outwards by the margin.</summary>
    /// <param name="margin">The margin; below zero moves the edges inwards.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(0)]
    [Arguments(3)]
    [Arguments(-2)]
    public async Task Grown_MovesEveryEdge(int margin)
    {
        const int left = 10;
        const int top = 20;
        const int right = 30;
        const int bottom = 50;

        var grown = PageRect.FromEdges(left, top, right, bottom).Grown(margin);

        await Assert.That(grown).IsEqualTo(PageRect.FromEdges(left - margin, top - margin, right + margin, bottom + margin));
    }
}
