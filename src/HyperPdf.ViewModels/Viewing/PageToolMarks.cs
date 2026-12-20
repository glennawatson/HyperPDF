// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using HyperCodecs.Imaging;
using HyperPdf.Core.Annotations;
using HyperPdf.Core.Geometry;
using HyperPdf.Core.Measuring;
using HyperPdf.ViewModels.FormFilling;
using HyperPdf.ViewModels.Markup;
using HyperPdf.ViewModels.Sidebar;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Controls.Sheets;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Adds the marks the page tools show: guides, comment badges, places to write, what is measured, placed, drawn or picked, and the text cursor.</summary>
internal static class PageToolMarks
{
    /// <summary>How many pages before and after the current one get badges and places to write, which covers the pages in view at any usual zoom.</summary>
    private const int PagesBeside = 8;

    /// <summary>The side of the dot at a measured point, in page units.</summary>
    private const double DotSide = 4;

    /// <summary>How far the ring of the focused field stands outside it, in page units.</summary>
    private const float RingGap = 2;

    /// <summary>How far the text cursor reaches above and below its character, as a share of its height, to span the line.</summary>
    private const float CaretOverhang = 0.3F;

    /// <summary>Half of a length.</summary>
    private const double Half = 0.5;

    /// <summary>The corners a measured area needs before its last side is drawn.</summary>
    private const int AreaCorners = 3;

    /// <summary>The thickness of the ink of a mark being placed, in page units.</summary>
    private const double InkWidth = 1.5;

    /// <summary>The bits of a colour that make it solid.</summary>
    private const uint Solid = 0xFF000000;

    /// <summary>The bits of a colour that let the text show through, as a highlighter does.</summary>
    private const uint Translucent = 0x60000000;

    /// <summary>Three dots, as a person about to speak shows in a chat, which a comment's badge reads.</summary>
    private const string Speech = "…";

    /// <summary>The paper of a comment's badge, a soft yellow as a paper note has.</summary>
    private const uint BadgePaper = 0xFFF2D675;

    /// <summary>The ink of a comment's badge.</summary>
    private const uint BadgeInk = 0xFF26221A;

    /// <summary>Adds the marks that stay as they are while the pointer moves.</summary>
    /// <param name="marks">The marks being collected.</param>
    /// <param name="tab">The tab.</param>
    internal static void AddSettled(List<SheetMark> marks, DocumentTabViewModel tab)
    {
        AddGuides(marks, tab);
        AddReadingOrder(marks, tab.TagsIfMade);
        AddNearPages(marks, tab);
    }

    /// <summary>Adds the marks of the tools in use.</summary>
    /// <param name="marks">The marks being collected.</param>
    /// <param name="tab">The tab.</param>
    internal static void AddLive(List<SheetMark> marks, DocumentTabViewModel tab)
    {
        AddEdited(marks, tab.ContentEditIfMade);
        AddMeasured(marks, tab.MeasureIfMade);
        AddPlaced(marks, tab);
        AddFocused(marks, tab.FormsIfMade);
        AddDrawn(marks, tab);
        AddPicked(marks, tab);
        AddCaret(marks, tab);
    }

    /// <summary>Adds a line between two points of a page.</summary>
    /// <param name="marks">The marks being collected.</param>
    /// <param name="page">The page.</param>
    /// <param name="from">One end.</param>
    /// <param name="to">The other.</param>
    /// <param name="color">The colour as 0xAARRGGBB, or 0 for the theme's.</param>
    /// <param name="thickness">The thickness on screen, or 0 for the theme's.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void AddLine(List<SheetMark> marks, int page, PagePoint from, PagePoint to, uint color, double thickness) =>
        marks.Add(new(page, from.X, from.Y, to.X - from.X, to.Y - from.Y, SheetMarkKind.Line) { Color = color, Thickness = thickness });

    /// <summary>Adds a small square dot centred on a point.</summary>
    /// <param name="marks">The marks being collected.</param>
    /// <param name="page">The page.</param>
    /// <param name="at">The point.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void AddDot(List<SheetMark> marks, int page, PagePoint at) =>
        marks.Add(new(page, at.X - (DotSide * Half), at.Y - (DotSide * Half), DotSide, DotSide, SheetMarkKind.Fill));

    /// <summary>Adds the alignment guides of every page as lines across it.</summary>
    /// <param name="marks">The marks being collected.</param>
    /// <param name="tab">The tab.</param>
    private static void AddGuides(List<SheetMark> marks, DocumentTabViewModel tab)
    {
        if (tab.GuidesIfMade is not { HasGuides: true } guides)
        {
            return;
        }

        var sizes = tab.Source.PageSizes;
        for (var page = 0; page < sizes.Length; page++)
        {
            var lines = guides.GetPageGuides(page);
            for (var i = 0; i < lines.Count; i++)
            {
                var at = lines[i].Points;
                marks.Add(lines[i].Vertical
                    ? new(page, at, 0, 0, sizes[page].Height, SheetMarkKind.Line)
                    : new(page, 0, at, sizes[page].Width, 0, SheetMarkKind.Line));
            }
        }
    }

    /// <summary>Outlines and numbers the tagged areas of a page in the order a screen reader speaks them.</summary>
    /// <param name="marks">The marks being collected.</param>
    /// <param name="tags">The tags, or <see langword="null"/>.</param>
    private static void AddReadingOrder(List<SheetMark> marks, TagsViewModel? tags)
    {
        if (tags is not { ShowReadingOrder: true, ReadingOrderPage: { } order })
        {
            return;
        }

        for (var i = 0; i < order.Regions.Count; i++)
        {
            var bounds = order.Regions[i].Bounds;
            marks.Add(PageMarkLists.Over(order.PageIndex, bounds, SheetMarkKind.Outline));
            marks.Add(PageMarkLists.Over(order.PageIndex, bounds, SheetMarkKind.Label) with { Text = (i + 1).ToString(CultureInfo.CurrentCulture) });
        }
    }

    /// <summary>Adds what only the pages round the current one show: the badges of comments, and the places to write while the Text tool is on.</summary>
    /// <param name="marks">The marks being collected.</param>
    /// <param name="tab">The tab.</param>
    private static void AddNearPages(List<SheetMark> marks, DocumentTabViewModel tab)
    {
        if (!tab.CanAnnotate)
        {
            return;
        }

        var last = Math.Min(tab.PageCount - 1, tab.CurrentPageIndex + PagesBeside);
        var found = tab.MarkBuffers.Annotations;
        for (var page = Math.Max(0, tab.CurrentPageIndex - PagesBeside); page <= last; page++)
        {
            tab.GetPageAnnotations(page, found);
            foreach (var comment in found)
            {
                if (!CommentBubbleMixins.HasCommentBadge(comment))
                {
                    continue;
                }

                var badge = CommentBubbleMixins.CommentBadgeBounds(comment);
                marks.Add(PageMarkLists.Over(page, badge, SheetMarkKind.Fill) with { Color = BadgePaper });
                marks.Add(PageMarkLists.Over(page, badge, SheetMarkKind.Text) with { Text = Speech, Color = BadgeInk });
            }

            AddPlacesToWrite(marks, tab.AnnotationsInUse, page);
        }
    }

    /// <summary>Outlines the places to write on a page while the Text tool is on and nothing is being typed.</summary>
    /// <param name="marks">The marks being collected.</param>
    /// <param name="annotations">The annotation tools, or <see langword="null"/>.</param>
    /// <param name="page">The page.</param>
    private static void AddPlacesToWrite(List<SheetMark> marks, AnnotationsViewModel? annotations, int page)
    {
        if (annotations is not { Tool: AnnotationTool.Text, TextEdit: null })
        {
            return;
        }

        foreach (var region in annotations.RegionsOn(page))
        {
            var bounds = region.Bounds;
            marks.Add(new(page, bounds.Left, bounds.Top, bounds.Width, bounds.Height, SheetMarkKind.Outline));
        }
    }

    /// <summary>Outlines the page object under the pointer and those picked; the picked one, or all of them together, has grips to resize it by.</summary>
    /// <param name="marks">The marks being collected.</param>
    /// <param name="edit">The editing of the page's own content, or <see langword="null"/>.</param>
    private static void AddEdited(List<SheetMark> marks, PageContentEditViewModel? edit)
    {
        if (edit is not { IsEditing: true })
        {
            return;
        }

        var picked = edit.Selected;
        if (edit.Hovered is { } hovered && (picked is null || hovered.Page != picked.Page || hovered.Object.Index != picked.Object.Index))
        {
            marks.Add(PageMarkLists.Over(hovered.Page, hovered.Object.Bounds, SheetMarkKind.Outline));
        }

        if (picked is null)
        {
            return;
        }

        if (edit.IsResizing)
        {
            marks.Add(PageMarkLists.Over(picked.Page, edit.ResizeBounds, SheetMarkKind.Handles));
            return;
        }

        var group = edit.Group;
        if (group.Length == 0)
        {
            marks.Add(PageMarkLists.Over(picked.Page, Dragged(edit, picked.Page, picked.Object.Bounds), SheetMarkKind.Handles));
            return;
        }

        // Several objects are outlined one by one, and one box with grips stands around them all.
        marks.Add(PageMarkLists.Over(picked.Page, Dragged(edit, picked.Page, picked.Object.Bounds), SheetMarkKind.Outline));
        foreach (var other in group)
        {
            marks.Add(PageMarkLists.Over(other.Page, Dragged(edit, other.Page, other.Object.Bounds), SheetMarkKind.Outline));
        }

        marks.Add(PageMarkLists.Over(picked.Page, Dragged(edit, picked.Page, edit.GroupBounds()), SheetMarkKind.Handles));
    }

    /// <summary>Gets a picked object's box shifted by how far the pick has been dragged.</summary>
    /// <param name="edit">The editing.</param>
    /// <param name="page">The page.</param>
    /// <param name="bounds">The box where the object is on the page.</param>
    /// <returns>The box to draw.</returns>
    private static PageRect Dragged(PageContentEditViewModel edit, int page, PageRect bounds) =>
        edit.DragPage == page ? bounds with { Left = bounds.Left + edit.DragDelta.X, Top = bounds.Top + edit.DragDelta.Y } : bounds;

    /// <summary>Adds the measurement: its lines, its points, and the result beside the last one.</summary>
    /// <param name="marks">The marks being collected.</param>
    /// <param name="measure">The measuring, or <see langword="null"/>.</param>
    private static void AddMeasured(List<SheetMark> marks, MeasureViewModel? measure)
    {
        if (measure is not { IsOn: true, Page: >= 0 and var page, Points: { Count: > 0 } points })
        {
            return;
        }

        for (var i = 0; i < points.Count; i++)
        {
            if (i > 0)
            {
                AddLine(marks, page, points[i - 1], points[i], 0, 0);
            }

            AddDot(marks, page, points[i]);
        }

        if (measure.Mode == MeasureMode.Area && points.Count >= AreaCorners)
        {
            AddLine(marks, page, points[^1], points[0], 0, 0);
        }

        if (measure.Result.Length > 0)
        {
            marks.Add(new(page, points[^1].X + DotSide, points[^1].Y + DotSide, 0, 0, SheetMarkKind.Label) { Text = measure.Result });
        }
    }

    /// <summary>Shows the signature or initials being placed as they will look, with an outline round them.</summary>
    /// <param name="marks">The marks being collected.</param>
    /// <param name="tab">The tab.</param>
    private static void AddPlaced(List<SheetMark> marks, DocumentTabViewModel tab)
    {
        if (tab.FillAndSignIfMade?.Placement is not { } placement)
        {
            return;
        }

        var mark = placement.Mark;
        if (mark.Style == SignatureMarkStyle.Typed)
        {
            marks.Add(PageMarkLists.Over(placement.Page, placement.Bounds, SheetMarkKind.Text) with { Text = mark.Text, Color = Solid });
        }
        else if (mark.Style == SignatureMarkStyle.Image)
        {
            marks.Add(PageMarkLists.Over(placement.Page, placement.Bounds, SheetMarkKind.Picture) with { Picture = PictureOf(tab.MarkBuffers, mark) });
        }
        else
        {
            AddStrokes(marks, placement, InkWidth * PageScale.Of(tab));
        }

        marks.Add(PageMarkLists.Over(placement.Page, placement.Bounds, SheetMarkKind.Outline));
    }

    /// <summary>Adds the strokes of a drawn mark where it is being placed.</summary>
    /// <param name="marks">The marks being collected.</param>
    /// <param name="placement">The mark and its place.</param>
    /// <param name="thickness">The thickness of the ink on screen.</param>
    private static void AddStrokes(List<SheetMark> marks, SignaturePlacement placement, double thickness)
    {
        var mark = placement.Mark;
        var rented = ArrayPool<PagePoint>.Shared.Rent(mark.Points.Length);
        try
        {
            SignatureMarkLayout.MapPoints(mark, placement.Bounds, rented);
            var start = 0;
            foreach (var length in mark.StrokeLengths.Span)
            {
                for (var i = start + 1; i < start + length; i++)
                {
                    AddLine(marks, placement.Page, rented[i - 1], rented[i], Solid, thickness);
                }

                start += length;
            }
        }
        finally
        {
            ArrayPool<PagePoint>.Shared.Return(rented);
        }
    }

    /// <summary>Gets the picture of an image mark, kept while the same mark is placed.</summary>
    /// <param name="buffers">What keeps it.</param>
    /// <param name="mark">The mark.</param>
    /// <returns>The picture.</returns>
    private static ImagePixels PictureOf(PageMarkBuffers buffers, SignatureMark mark)
    {
        if (ReferenceEquals(buffers.PictureOf, mark) && buffers.Picture is { } kept)
        {
            return kept;
        }

        var pixels = new byte[mark.Pixels.Length];
        ImageAlpha.Premultiply(mark.Pixels.Span, pixels);
        buffers.PictureOf = mark;
        buffers.Picture = new((int)mark.Width, (int)mark.Height, pixels);
        return buffers.Picture;
    }

    /// <summary>Rings the form field that has the keyboard, so it is clear where Space and Tab act. A field being typed in shows its own editor.</summary>
    /// <param name="marks">The marks being collected.</param>
    /// <param name="forms">The form, or <see langword="null"/>.</param>
    private static void AddFocused(List<SheetMark> marks, FormsViewModel? forms)
    {
        if (forms is { Focused: { } field, Editing: null })
        {
            marks.Add(PageMarkLists.Over(field.PageIndex, field.Bounds.Grown(RingGap), SheetMarkKind.Outline));
        }
    }

    /// <summary>Adds what is being drawn: ink as it is traced, the sides of a polygon so far, or the shape dragged out.</summary>
    /// <param name="marks">The marks being collected.</param>
    /// <param name="tab">The tab.</param>
    private static void AddDrawn(List<SheetMark> marks, DocumentTabViewModel tab)
    {
        var drawing = tab.Drawing;
        var points = CollectionsMarshal.AsSpan(drawing.Points);
        if (!points.IsEmpty && tab.AnnotationsInUse is { } annotations)
        {
            var isHighlighter = annotations.Tool == AnnotationTool.FreehandHighlight;
            var color = (annotations.Color & ~Solid) | (isHighlighter ? Translucent : Solid);
            var width = (isHighlighter ? AnnotationsViewModel.HighlighterWidth : annotations.LineWidth) * PageScale.Of(tab);
            for (var i = 1; i < points.Length; i++)
            {
                AddLine(marks, drawing.Page, points[i - 1], points[i], color, width);
            }

            if (AnnotationToolKinds.GetPolygonKind(annotations.Tool) is not null)
            {
                AddCorners(marks, drawing, points);
            }
        }

        AddShape(marks, drawing);
    }

    /// <summary>Adds a dot at each corner of a polygon being drawn, and the side that follows the pointer.</summary>
    /// <param name="marks">The marks being collected.</param>
    /// <param name="drawing">The drawing.</param>
    /// <param name="corners">The corners so far.</param>
    private static void AddCorners(List<SheetMark> marks, PageDrawingState drawing, ReadOnlySpan<PagePoint> corners)
    {
        foreach (var corner in corners)
        {
            AddDot(marks, drawing.Page, corner);
        }

        if (drawing.FreeEnd is { } free)
        {
            AddLine(marks, drawing.Page, corners[^1], free, 0, 0);
        }
    }

    /// <summary>Adds the shape or the area being dragged out.</summary>
    /// <param name="marks">The marks being collected.</param>
    /// <param name="drawing">The drawing.</param>
    private static void AddShape(List<SheetMark> marks, PageDrawingState drawing)
    {
        if (drawing.Shape is AnnotationKind.Line or AnnotationKind.Arrow)
        {
            AddLine(marks, drawing.Page, drawing.From, drawing.To, 0, 0);
            return;
        }

        if (drawing.Box is not { IsUsable: true } box)
        {
            return;
        }

        marks.Add(new(box.Sheet, box.X, box.Y, box.Width, box.Height, drawing.Shape == AnnotationKind.Ellipse ? SheetMarkKind.Ellipse : SheetMarkKind.Outline));
    }

    /// <summary>Outlines the picked comment, with grips when it can be resized. While it is moved or resized its new place is outlined instead.</summary>
    /// <param name="marks">The marks being collected.</param>
    /// <param name="tab">The tab.</param>
    private static void AddPicked(List<SheetMark> marks, DocumentTabViewModel tab)
    {
        if (tab.PickedAnnotation is not { } picked || tab.Drawing.IsDrawing)
        {
            return;
        }

        marks.Add(PageMarkLists.Over(picked.PageIndex, picked.Bounds, AnnotationRules.CanResize(picked) ? SheetMarkKind.Handles : SheetMarkKind.Outline));
    }

    /// <summary>Adds the text cursor while caret mode is on.</summary>
    /// <param name="marks">The marks being collected.</param>
    /// <param name="tab">The tab.</param>
    private static void AddCaret(List<SheetMark> marks, DocumentTabViewModel tab)
    {
        if (!tab.IsCaretMode || !PageCaret.TryGetBounds(tab, out var glyph))
        {
            return;
        }

        var overhang = glyph.Height * CaretOverhang;
        marks.Add(new(tab.Caret.Page, glyph.Left, glyph.Top - overhang, 0, glyph.Height + overhang + overhang, SheetMarkKind.Caret));
    }
}
