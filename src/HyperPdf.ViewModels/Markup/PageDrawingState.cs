// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Annotations;
using HyperPdf.Core.Geometry;
using HyperPresentation.Controls.Sheets;

namespace HyperPdf.ViewModels.Markup;

/// <summary>A drawing on the pages that is not finished yet: the ink traced or corners clicked on one page, or a shape or area being dragged.</summary>
[DebuggerDisplay("PageDrawingState: page {Page}, {Points.Count} points, {Shape}")]
public sealed class PageDrawingState
{
    /// <summary>How many points the list has room for before it grows, enough for a short stroke.</summary>
    private const int StartingPoints = 256;

    /// <summary>Where the drag being followed started, or <see langword="null"/> while none is.</summary>
    private SheetPoint? _heldFrom;

    /// <summary>Gets the page the drawing is on, or -1 when nothing is being drawn.</summary>
    public int Page { get; private set; } = -1;

    /// <summary>Gets the ink points traced or corners clicked, in page units; the list is kept and reused from one drawing to the next.</summary>
    public List<PagePoint> Points { get; } = [with(StartingPoints)];

    /// <summary>Gets or sets the box being dragged out, or a comment's new place, or an empty box.</summary>
    public SheetArea Box { get; set; }

    /// <summary>Gets a value indicating whether anything is being drawn.</summary>
    public bool IsDrawing => Points.Count > 0 || Box.IsUsable || Shape is not null;

    /// <summary>Gets or sets the loose end of a polygon's next side, or <see langword="null"/> while the pointer is off its page.</summary>
    internal PagePoint? FreeEnd { get; set; }

    /// <summary>Gets the shape being dragged out, or <see langword="null"/> for a plain box.</summary>
    internal AnnotationKind? Shape { get; private set; }

    /// <summary>Gets where the shape's drag started.</summary>
    internal PagePoint From { get; private set; }

    /// <summary>Gets where the shape's drag is now.</summary>
    internal PagePoint To { get; private set; }

    /// <summary>Gets or sets the comment being moved or resized, or <see langword="null"/>.</summary>
    internal PageAnnotation? Moved { get; set; }

    /// <summary>Gets or sets the grip it is resized by, or none while it is moved.</summary>
    internal SheetGrip Grip { get; set; }

    /// <summary>Starts a new drawing on a page, dropping any unfinished one.</summary>
    /// <param name="page">The page.</param>
    public void Begin(int page)
    {
        Points.Clear();
        Box = default;
        FreeEnd = null;
        Shape = null;
        Page = page;
    }

    /// <summary>Drops the drawing.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public void Clear() => Begin(-1);

    /// <summary>Follows a drag, and tells whether this is its first span, which is when what it acts on is chosen.</summary>
    /// <param name="span">The span dragged.</param>
    /// <returns><see langword="true"/> for the first span of a drag.</returns>
    internal bool IsFirst(in SheetSpan span)
    {
        var isFirst = _heldFrom != span.Start;
        _heldFrom = span.IsFinished ? null : span.Start;
        return isFirst;
    }

    /// <summary>Shows a shape as it is dragged out.</summary>
    /// <param name="span">The span dragged.</param>
    /// <param name="kind">The shape.</param>
    internal void Drag(in SheetSpan span, AnnotationKind kind)
    {
        Begin(span.Start.Sheet);
        Box = SheetArea.Between(span.Start, span.End);
        Shape = kind;
        From = new((float)span.Start.X, (float)span.Start.Y);
        To = span.End.Sheet == span.Start.Sheet ? new((float)span.End.X, (float)span.End.Y) : From;
    }
}
