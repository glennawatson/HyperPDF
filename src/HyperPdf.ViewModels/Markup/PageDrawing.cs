// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPdf.ViewModels.Reading;
using HyperPresentation.Controls.Sheets;

namespace HyperPdf.ViewModels.Markup;

/// <summary>
/// What a drag or a click on the pages does while an annotation tool is chosen: shapes are dragged out, freehand ink follows the
/// pointer, text marks cover the text dragged over, polygons take a corner per click, and the click tools place what they make.
/// </summary>
public static class PageDrawing
{
    /// <summary>How near the first or last corner, in page units, a click closes a polygon or ends connected lines.</summary>
    private const double CloseReach = 6;

    /// <summary>The side of the dot drawn at each point of ink being traced, and at each corner of a polygon, in page units.</summary>
    private const double DotSide = 3;

    /// <summary>Half a dot, to centre it on its point.</summary>
    private const double HalfDot = DotSide / 2;

    /// <summary>Gets what a drag with the main button does on the pages: only the hand tool with no annotation tool moves them.</summary>
    /// <param name="pageTool">The page tool.</param>
    /// <param name="annotationTool">The annotation tool.</param>
    /// <returns>The pointer mode.</returns>
    public static SheetPointerMode ModeOf(PageTool pageTool, AnnotationTool annotationTool) =>
        annotationTool == AnnotationTool.Select && pageTool == PageTool.Hand ? SheetPointerMode.Pan : SheetPointerMode.Choose;

    /// <summary>Acts on a drag for a drag tool: follows it while held and adds what it draws when let go.</summary>
    /// <param name="annotations">The annotation tools.</param>
    /// <param name="drawing">The drawing in progress.</param>
    /// <param name="selection">The text selection the text marks use.</param>
    /// <param name="document">The document.</param>
    /// <param name="span">The span dragged.</param>
    /// <returns>A signal that ends once anything the drag asked for is added.</returns>
    public static IObservable<RxVoid> Drag(AnnotationsViewModel annotations, PageDrawingState drawing, TextSelection selection, IDocument document, SheetSpan span)
    {
        ArgumentNullException.ThrowIfNull(annotations);
        ArgumentNullException.ThrowIfNull(drawing);
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(document);
        var tool = annotations.Tool;
        if (AnnotationsViewModel.GetMarkupKind(tool) is { } markup)
        {
            MarkText(annotations, selection, document, span, markup);
            return DoneSignal.Instance;
        }

        if (tool is AnnotationTool.Draw or AnnotationTool.FreehandHighlight)
        {
            Trace(annotations, drawing, span, tool == AnnotationTool.Draw ? AnnotationKind.Ink : AnnotationKind.FreehandHighlight);
            return DoneSignal.Instance;
        }

        return AnnotationsViewModel.GetShapeKind(tool) is { } shape ? Shape(annotations, drawing, span, shape) : DoneSignal.Instance;
    }

    /// <summary>Acts on a click for a click tool, or adds a corner for a polygon tool.</summary>
    /// <param name="annotations">The annotation tools.</param>
    /// <param name="drawing">The drawing in progress.</param>
    /// <param name="point">The point clicked.</param>
    /// <returns><see langword="true"/> when the tool used the click, so it does not follow a link.</returns>
    public static bool Click(AnnotationsViewModel annotations, PageDrawingState drawing, SheetPoint point)
    {
        ArgumentNullException.ThrowIfNull(annotations);
        ArgumentNullException.ThrowIfNull(drawing);
        var tool = annotations.Tool;
        if (tool == AnnotationTool.Select)
        {
            return false;
        }

        if (!point.IsOnSheet)
        {
            return true;
        }

        var at = new PagePoint((float)point.X, (float)point.Y);
        if (AnnotationsViewModel.GetPolygonKind(tool) is { } polygon)
        {
            AddCorner(annotations, drawing, point.Sheet, at, polygon);
            return true;
        }

        ClickTools.Run(annotations, point.Sheet, at, true);
        return true;
    }

    /// <summary>Adds the marks that show a drawing in progress: a dot at each traced point or corner, and the box of a dragged shape.</summary>
    /// <param name="drawing">The drawing in progress.</param>
    /// <param name="marks">The marks being filled.</param>
    /// <param name="next">The first free place.</param>
    /// <returns>The next free place.</returns>
    public static int AddMarks(PageDrawingState drawing, SheetMark[] marks, int next)
    {
        ArgumentNullException.ThrowIfNull(drawing);
        ArgumentNullException.ThrowIfNull(marks);
        var points = drawing.Points;
        for (var index = 0; index < points.Count; index++)
        {
            var point = points[index];
            marks[next] = new(drawing.Page, point.X - HalfDot, point.Y - HalfDot, DotSide, DotSide, SheetMarkKind.Current);
            next++;
        }

        if (drawing.Box.IsUsable)
        {
            var box = drawing.Box;
            marks[next] = new(box.Sheet, box.X, box.Y, box.Width, box.Height, SheetMarkKind.Outline);
            next++;
        }

        return next;
    }

    /// <summary>Counts the marks that show a drawing in progress.</summary>
    /// <param name="drawing">The drawing in progress.</param>
    /// <returns>The count.</returns>
    public static int CountMarks(PageDrawingState drawing)
    {
        ArgumentNullException.ThrowIfNull(drawing);
        return drawing.Points.Count + (drawing.Box.IsUsable ? 1 : 0);
    }

    /// <summary>Selects the text a drag covers and marks it when let go, then lets the selection go.</summary>
    /// <param name="annotations">The annotation tools.</param>
    /// <param name="selection">The selection.</param>
    /// <param name="document">The document.</param>
    /// <param name="span">The span dragged.</param>
    /// <param name="kind">The mark.</param>
    private static void MarkText(AnnotationsViewModel annotations, TextSelection selection, IDocument document, in SheetSpan span, AnnotationKind kind)
    {
        _ = PageTextChoosing.Follow(selection, document, span);
        if (!span.IsFinished || !selection.TryGet(out var start, out var end))
        {
            return;
        }

        var lines = new Dictionary<int, List<PageRect>>(end.Page - start.Page + 1);
        for (var page = start.Page; page <= end.Page; page++)
        {
            lines[page] = [.. selection.GetRects(document, page)];
        }

        var color = kind switch
        {
            AnnotationKind.StrikeOut => AnnotationColors.Clay,
            AnnotationKind.Redaction => 0U,
            _ => annotations.Color,
        };
        _ = annotations.MarkText(kind, lines, color);
        selection.Clear();
    }

    /// <summary>Follows freehand ink on the page it started on, and adds it as one stroke when let go.</summary>
    /// <param name="annotations">The annotation tools.</param>
    /// <param name="drawing">The drawing in progress.</param>
    /// <param name="span">The span dragged.</param>
    /// <param name="kind">Ink or a freehand highlight.</param>
    private static void Trace(AnnotationsViewModel annotations, PageDrawingState drawing, in SheetSpan span, AnnotationKind kind)
    {
        if (!span.Start.IsOnSheet)
        {
            return;
        }

        if (drawing.Page != span.Start.Sheet || drawing.Points.Count == 0)
        {
            drawing.Begin(span.Start.Sheet);
            drawing.Points.Add(new((float)span.Start.X, (float)span.Start.Y));
        }

        // A point off the page the ink started on is left out, so a stroke never jumps between pages.
        if (span.End.Sheet == drawing.Page)
        {
            drawing.Points.Add(new((float)span.End.X, (float)span.End.Y));
        }

        if (!span.IsFinished)
        {
            return;
        }

        var points = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(drawing.Points);
        _ = points.Length > 1 && annotations.AddInk(drawing.Page, points, [points.Length], kind);
        drawing.Clear();
    }

    /// <summary>Outlines a shape's box while it is dragged and adds the shape when let go on the page it started on.</summary>
    /// <param name="annotations">The annotation tools.</param>
    /// <param name="drawing">The drawing in progress.</param>
    /// <param name="span">The span dragged.</param>
    /// <param name="kind">The shape.</param>
    /// <returns>A signal that ends once the shape is added; a callout asks for its text first.</returns>
    private static IObservable<RxVoid> Shape(AnnotationsViewModel annotations, PageDrawingState drawing, in SheetSpan span, AnnotationKind kind)
    {
        var box = SheetArea.Between(span.Start, span.End);
        drawing.Box = span.IsFinished ? default : box;
        if (!span.IsFinished || !box.IsUsable)
        {
            return DoneSignal.Instance;
        }

        var start = new PagePoint((float)span.Start.X, (float)span.Start.Y);
        var end = new PagePoint((float)span.End.X, (float)span.End.Y);
        if (kind == AnnotationKind.Callout)
        {
            return annotations.AddCallout(box.Sheet, start, end);
        }

        _ = annotations.AddShape(box.Sheet, kind, start, end);
        return DoneSignal.Instance;
    }

    /// <summary>
    /// Adds a corner to a polygon, closed shape or connected lines. A click near the first corner closes a polygon or cloud, and a
    /// click near the last corner ends connected lines; a click on another page starts again there.
    /// </summary>
    /// <param name="annotations">The annotation tools.</param>
    /// <param name="drawing">The drawing in progress.</param>
    /// <param name="page">The page clicked.</param>
    /// <param name="point">The point clicked.</param>
    /// <param name="kind">The shape.</param>
    private static void AddCorner(AnnotationsViewModel annotations, PageDrawingState drawing, int page, PagePoint point, AnnotationKind kind)
    {
        var corners = drawing.Points;
        if (drawing.Page != page)
        {
            drawing.Begin(page);
        }

        if (corners.Count > 1)
        {
            var ends = kind == AnnotationKind.PolyLine ? corners[^1] : corners[0];
            if (Math.Abs(ends.X - point.X) <= CloseReach && Math.Abs(ends.Y - point.Y) <= CloseReach)
            {
                _ = annotations.AddPolygon(page, kind, System.Runtime.InteropServices.CollectionsMarshal.AsSpan(corners));
                drawing.Clear();
                return;
            }
        }

        corners.Add(point);
    }
}
