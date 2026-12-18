// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Geometry;
using HyperPresentation.Controls.Sheets;

namespace HyperPdf.ViewModels.Markup;

/// <summary>A drawing on the pages that is not finished yet: the ink traced or corners clicked on one page, or a shape's box.</summary>
[DebuggerDisplay("PageDrawingState: page {Page}, {Points.Count} points")]
public sealed class PageDrawingState
{
    /// <summary>How many points the list has room for before it grows, enough for a short stroke.</summary>
    private const int StartingPoints = 256;

    /// <summary>Gets the page the points are on, or -1 when nothing is being drawn.</summary>
    public int Page { get; private set; } = -1;

    /// <summary>Gets the ink points traced or corners clicked, in page units; the list is kept and reused from one drawing to the next.</summary>
    public List<PagePoint> Points { get; } = [with(StartingPoints)];

    /// <summary>Gets or sets the box of a shape being dragged, or an empty box.</summary>
    public SheetArea Box { get; set; }

    /// <summary>Gets a value indicating whether anything is being drawn.</summary>
    public bool IsDrawing => Points.Count > 0 || Box.IsUsable;

    /// <summary>Starts a new drawing on a page, dropping any unfinished one.</summary>
    /// <param name="page">The page.</param>
    public void Begin(int page)
    {
        Points.Clear();
        Box = default;
        Page = page;
    }

    /// <summary>Drops the drawing.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public void Clear() => Begin(-1);
}
