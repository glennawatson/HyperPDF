// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Printing;

namespace HyperPdf.Core.Tests.Printing;

/// <summary>Tests how several pages share a sheet of paper.</summary>
public sealed class SheetGridTests
{
    /// <summary>Each number of pages has its grid, and two and six pages turn the sheet sideways.</summary>
    /// <param name="pages">The pages on a sheet.</param>
    /// <param name="columns">The columns.</param>
    /// <param name="rows">The rows.</param>
    /// <param name="sideways">Whether the sheet is turned.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(1, 1, 1, false)]
    [Arguments(2, 2, 1, true)]
    [Arguments(4, 2, 2, false)]
    [Arguments(6, 3, 2, true)]
    [Arguments(9, 3, 3, false)]
    [Arguments(16, 4, 4, false)]
    [Arguments(5, 1, 1, false)]
    public async Task EachNumberOfPagesHasItsGrid(int pages, int columns, int rows, bool sideways) =>
        await Assert.That(SheetGrid.GetGrid(pages)).IsEqualTo(new(columns, rows, sideways));

    /// <summary>Each paper has its size in points, with its sides swapped when the sheet is turned.</summary>
    /// <param name="paper">The paper.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(PaperSize.A4, 595.28F, 841.89F)]
    [Arguments(PaperSize.Letter, 612F, 792F)]
    [Arguments(PaperSize.A3, 841.89F, 1190.55F)]
    [Arguments(PaperSize.A5, 419.53F, 595.28F)]
    [Arguments(PaperSize.Legal, 612F, 1008F)]
    [Arguments(PaperSize.Tabloid, 792F, 1224F)]
    public async Task EachPaperHasItsSize(PaperSize paper, float width, float height)
    {
        var turned = SheetGrid.GetSheetSize(paper, true);

        await Assert.That(SheetGrid.GetSheetSize(paper, false)).IsEqualTo(new(width, height));
        await Assert.That(turned.Width).IsEqualTo(height);
        await Assert.That(turned.Height).IsEqualTo(width);
    }
}
