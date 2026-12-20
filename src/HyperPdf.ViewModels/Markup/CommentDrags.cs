// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPdf.ViewModels.Reading;
using HyperPdf.ViewModels.Viewing;
using HyperPresentation.Controls.Sheets;
using HyperPresentation.Core.Input;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Moves or resizes a comment by a drag with no annotation tool: by a grip of the picked one, or by any comment that can move.</summary>
internal static class CommentDrags
{
    /// <summary>The least side a comment can be dragged to, in page units.</summary>
    private const double LeastSide = 4;

    /// <summary>Acts on a drag: its new place is outlined while held, and it goes there when let go. A drag that starts anywhere else is left to the page tool.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="document">The document.</param>
    /// <param name="span">The span dragged.</param>
    /// <param name="isFirst">Whether the drag has just started.</param>
    /// <returns><see langword="true"/> when the drag moves or resizes a comment.</returns>
    internal static bool Follow(DocumentTabViewModel tab, IDocument document, in SheetSpan span, bool isFirst)
    {
        var drawing = tab.Drawing;
        if (isFirst)
        {
            Grab(tab, document, span.Start);
        }

        if (drawing.Moved is not { } moved)
        {
            return false;
        }

        // Over another page the comment stays where it last was on its own.
        var to = span.End.Sheet == moved.PageIndex ? Placed(moved.Bounds, drawing.Grip, span) : moved.Bounds;
        if (!span.IsFinished)
        {
            drawing.Box = new(moved.PageIndex, to.Left, to.Top, to.Width, to.Height);
            return true;
        }

        drawing.Box = default;
        drawing.Moved = null;
        _ = to != moved.Bounds && tab.Annotations.Move(moved, to, false);
        return true;
    }

    /// <summary>Chooses what a drag takes hold of: a grip of the picked comment, or the comment under its start, which is picked.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="document">The document.</param>
    /// <param name="start">Where the drag starts.</param>
    private static void Grab(DocumentTabViewModel tab, IDocument document, in SheetPoint start)
    {
        var drawing = tab.Drawing;
        drawing.Moved = null;
        drawing.Grip = SheetGrip.None;
        if (!tab.HasAnnotationsOn(start.Sheet, tab.PickScratch))
        {
            return;
        }

        var at = new PagePoint((float)start.X, (float)start.Y);
        var annotations = tab.Annotations;
        if (annotations.Selected is { } picked && picked.PageIndex == start.Sheet && AnnotationRules.CanResize(picked))
        {
            drawing.Grip = PageHover.GripAt(tab, picked.Bounds, at);
            if (drawing.Grip != SheetGrip.None)
            {
                drawing.Moved = picked;
                return;
            }
        }

        if (annotations.HitTest(start.Sheet, at) is not { IsMovable: true } hit || IsTextFirst(annotations.Selected, hit, document, at))
        {
            return;
        }

        annotations.Select(hit);
        drawing.Moved = hit;
    }

    /// <summary>Gets whether a drag on a comment selects the text under it instead: an outline drawn around text leaves the text to be selected until it is picked.</summary>
    /// <param name="picked">The comment picked, or <see langword="null"/>.</param>
    /// <param name="hit">The comment under the drag.</param>
    /// <param name="document">The document.</param>
    /// <param name="at">Where the drag starts.</param>
    /// <returns><see langword="true"/> when the text comes first.</returns>
    private static bool IsTextFirst(PageAnnotation? picked, PageAnnotation hit, IDocument document, PagePoint at) =>
        AnnotationRules.IsOutline(hit.Kind)
        && (picked is null || picked.PageIndex != hit.PageIndex || picked.Index != hit.Index)
        && PageWords.At(document, hit.PageIndex, at).Page >= 0;

    /// <summary>Gets a comment's box as it is moved or resized by a drag.</summary>
    /// <param name="bounds">The box before the drag.</param>
    /// <param name="grip">The grip held, or none to move it.</param>
    /// <param name="span">The span dragged.</param>
    /// <returns>The box.</returns>
    private static PageRect Placed(in PageRect bounds, SheetGrip grip, in SheetSpan span)
    {
        if (grip == SheetGrip.None)
        {
            return bounds with { Left = bounds.Left + (float)(span.End.X - span.Start.X), Top = bounds.Top + (float)(span.End.Y - span.Start.Y) };
        }

        var keepsShape = (span.End.Held & KeyModifiers.Shift) != 0;
        var to = SheetGrips.Drag(new(bounds.Left, bounds.Top, bounds.Width, bounds.Height), grip, span.End.X, span.End.Y, LeastSide, keepsShape);
        return new((float)to.X, (float)to.Y, (float)to.Width, (float)to.Height);
    }
}
