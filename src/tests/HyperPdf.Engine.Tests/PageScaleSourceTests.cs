// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdf.Core.Measuring;
using HyperPdf.TestAssets;

namespace HyperPdf.Engine.Tests;

/// <summary>Checks the scale exposed to the viewer's measuring tool.</summary>
public sealed class PageScaleSourceTests
{
    /// <summary>The measuring tool receives the viewport's declared scale, not the default paper scale.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task GetScale_DeclaredViewport_ReturnsDrawingScale(CancellationToken cancellationToken)
    {
        using var test = new HyperPdfTestDocument(TestPdf.CreateWithViewport());
        var source = DocumentFeature<IPageScaleSource>.Cast(test.Document)!;

        var scale = source.GetScale(0, cancellationToken);

        await Assert.That(scale?.ToString()).IsEqualTo(TestPdf.ViewportScale);
    }
}
