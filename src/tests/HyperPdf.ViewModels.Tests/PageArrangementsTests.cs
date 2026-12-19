// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Layout;
using HyperPdf.ViewModels.Viewing;
using HyperPresentation.Controls.Sheets;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks which arrangement of pages each layout and way of scrolling gives.</summary>
public sealed class PageArrangementsTests
{
    /// <summary>The layout decides when the pages scroll down; pages that run across or wrap are never paired.</summary>
    /// <param name="layout">The layout chosen.</param>
    /// <param name="scroll">The way of scrolling chosen.</param>
    /// <param name="expected">The arrangement shown.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(PageLayoutMode.Single, ScrollMode.Vertical, SheetArrangement.Column)]
    [Arguments(PageLayoutMode.Dual, ScrollMode.Vertical, SheetArrangement.Spread)]
    [Arguments(PageLayoutMode.DualCover, ScrollMode.Vertical, SheetArrangement.CoveredSpread)]
    [Arguments(PageLayoutMode.Dual, ScrollMode.Horizontal, SheetArrangement.Row)]
    [Arguments(PageLayoutMode.DualCover, ScrollMode.Wrapped, SheetArrangement.Wrapped)]
    public async Task Of_PairsPagesOnlyWhenTheyScrollDown(PageLayoutMode layout, ScrollMode scroll, SheetArrangement expected) =>
        await Assert.That(PageArrangements.Of(layout, scroll)).IsEqualTo(expected);
}
