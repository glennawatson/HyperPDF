// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Geometry;
using HyperPdf.Core.Tests.Fakes;
using HyperPresentation.Controls.Sheets;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks that a document's pages reach a sheet view as sheets: their count, sizes in points, rendering and closing.</summary>
public sealed class DocumentSheetsTests
{
    /// <summary>The tile identity the tests use.</summary>
    private const int Id = 7;

    /// <summary>The side of the rendered part in pixels.</summary>
    private const int Side = 4;

    /// <summary>The bytes per pixel.</summary>
    private const int Bytes = 4;

    /// <summary>The size of the first page, US Letter in points.</summary>
    private static readonly PageSize Letter = new(612, 792);

    /// <summary>The size of the second page in points.</summary>
    private static readonly PageSize Small = new(300, 400);

    /// <summary>Verifies that the sheets are the document's pages, in points, and render through the document until it closes.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Sheets_AreThePages()
    {
        var document = new FakeDocument("/docs/a.pdf", Letter, Small);
        var sheets = new DocumentSheets(document, Id);
        var pixels = new byte[Side * Side * Bytes];
        SheetRender second = new(1, 1, 0, 0);
        SheetRender first = new(0, 1, 0, 0);

        var rendered = sheets.Render(second, new(pixels, Side, Side, Side * Bytes));
        var prepared = sheets.PrepareAhead(first, CancellationToken.None);
        var open = sheets.IsDisposed;
        document.Dispose();

        await Assert.That(sheets.Id).IsEqualTo(Id);
        await Assert.That(sheets.SheetCount).IsEqualTo(1 + 1);
        SheetSize expected = new(Small.Width, Small.Height);
        await Assert.That(sheets.SizeOf(1)).IsEqualTo(expected);
        await Assert.That(rendered).IsTrue();
        await Assert.That(document.RenderCount).IsEqualTo(1);
        await Assert.That(prepared).IsTrue();
        await Assert.That(document.PreparedAhead).Contains(0);
        await Assert.That(open).IsFalse();
        await Assert.That(sheets.IsDisposed).IsTrue();
    }
}
