// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Geometry;

namespace HyperPdf.Core.Tests.Layout;

/// <summary>Rectangles on a page.</summary>
public sealed class PageRectTests
{
    /// <summary>Verifies every edge moves outwards by the margin.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Grown_MovesEveryEdgeOutwards() =>
        await Assert.That(PageRect.FromEdges(10, 20, 30, 50).Grown(3)).IsEqualTo(PageRect.FromEdges(7, 17, 33, 53));
}
