// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPdf.ViewModels.Reading;
using HyperPresentation.Controls.Sheets;
using HyperPresentation.Core.Input;
using ReactiveUI.Primitives.Advanced;

namespace HyperPdf.ViewModels.Markup;

/// <summary>
/// What a drag or a click on the pages does while an annotation tool is chosen: shapes are dragged out, freehand ink follows the
/// pointer, text marks cover the text dragged over, polygons take a corner per click, and the click tools place what they make.
/// </summary>
public static class PageDrawing
{
    /// <summary>The shortest line a drag draws, in page units, so a shaky click draws none.</summary>
    private const float LeastLine = 2F;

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
        if (AnnotationToolKinds.GetMarkupKind(tool) is { } markup)
        {
            MarkText(annotations, selection, document, span, markup);
            return ImmutableReturnRxVoidSignal.Instance;
        }

        if (tool is AnnotationTool.Draw or AnnotationTool.FreehandHighlight)
        {
            Trace(annotations, drawing, span, tool == AnnotationTool.Draw ? AnnotationKind.Ink : AnnotationKind.FreehandHighlight);
            return ImmutableReturnRxVoidSignal.Instance;
        }

        return AnnotationToolKinds.GetShapeKind(tool) is { } shape ? Shape(annotations, drawing, span, shape) : ImmutableReturnRxVoidSignal.Instance;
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

        if (AnnotationToolKinds.GetPolygonKind(tool) is { } polygon)
        {
            PagePolygons.Click(annotations, drawing, point, polygon);
            return true;
        }

        ClickTools.Run(annotations, point.Sheet, new((float)point.X, (float)point.Y), (point.Held & KeyModifiers.Alt) == 0);
        return true;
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

    /// <summary>Shows a shape while it is dragged and adds it when let go on the page it started on.</summary>
    /// <param name="annotations">The annotation tools.</param>
    /// <param name="drawing">The drawing in progress.</param>
    /// <param name="span">The span dragged.</param>
    /// <param name="kind">The shape.</param>
    /// <returns>A signal that ends once the shape is added; a callout asks for its text first.</returns>
    private static IObservable<RxVoid> Shape(AnnotationsViewModel annotations, PageDrawingState drawing, in SheetSpan span, AnnotationKind kind)
    {
        if (!span.Start.IsOnSheet)
        {
            return ImmutableReturnRxVoidSignal.Instance;
        }

        drawing.Drag(span, kind);
        if (!span.IsFinished)
        {
            return ImmutableReturnRxVoidSignal.Instance;
        }

        var page = drawing.Page;
        var start = drawing.From;
        var end = drawing.To;
        var isDrawn = kind is AnnotationKind.Line or AnnotationKind.Arrow ? Math.Abs(end.X - start.X) + Math.Abs(end.Y - start.Y) >= LeastLine : drawing.Box.IsUsable;
        drawing.Clear();
        if (!isDrawn)
        {
            return ImmutableReturnRxVoidSignal.Instance;
        }

        if (kind == AnnotationKind.Callout)
        {
            return annotations.AddCallout(page, start, end);
        }

        _ = annotations.AddShape(page, kind, start, end);
        return ImmutableReturnRxVoidSignal.Instance;
    }
}
