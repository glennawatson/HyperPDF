// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Layout;
using HyperPresentation.Controls.Sheets;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Gives the way the page view sets out its pages for the reader's choices of layout and scrolling.</summary>
internal static class PageArrangements
{
    /// <summary>Gets the arrangement for a layout and a way of scrolling. Pages that run across or wrap are not paired, so there the layout changes nothing.</summary>
    /// <param name="layout">The layout.</param>
    /// <param name="scroll">The way of scrolling.</param>
    /// <returns>The arrangement.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static SheetArrangement Of(PageLayoutMode layout, ScrollMode scroll) => scroll switch
    {
        ScrollMode.Horizontal => SheetArrangement.Row,
        ScrollMode.Wrapped => SheetArrangement.Wrapped,
        _ when layout == PageLayoutMode.Dual => SheetArrangement.Spread,
        _ when layout == PageLayoutMode.DualCover => SheetArrangement.CoveredSpread,
        _ => SheetArrangement.Column,
    };
}
