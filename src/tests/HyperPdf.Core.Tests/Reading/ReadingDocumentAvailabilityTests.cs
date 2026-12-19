// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Reading;

namespace HyperPdf.Core.Tests.Reading;

/// <summary>Checks that a reading document tells a page it cannot read yet from a page with no text.</summary>
public sealed class ReadingDocumentAvailabilityTests
{
    /// <summary>The page asked for.</summary>
    private const int Page = 0;

    /// <summary>Verifies that no text source gives no page, so a caller knows to ask again.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task TryGetPage_NoTextSource_ReturnsNothing()
    {
        var document = ReadingDocument.Create(static () => null, [PageBuilder.Letter]);

        await Assert.That(document.TryGetPage(Page)).IsNull();
    }

    /// <summary>Verifies that no text source still gives an empty page to a caller that has no use for the difference.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task GetPage_NoTextSource_ReturnsAnEmptyPage()
    {
        var document = ReadingDocument.Create(static () => null, [PageBuilder.Letter]);

        var page = document.GetPage(Page);

        await Assert.That(page.PageIndex).IsEqualTo(Page);
        await Assert.That(page.Blocks.Length).IsEqualTo(0);
    }
}
