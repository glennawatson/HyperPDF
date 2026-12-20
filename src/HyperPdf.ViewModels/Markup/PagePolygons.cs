// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;
using HyperPdf.Core.Annotations;
using HyperPdf.Core.Geometry;
using HyperPresentation.Controls.Sheets;
using HyperPresentation.Core.Input;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Draws polygons, clouds and connected lines a corner per click: finished by a double click, Enter or a click near the end, and taken back with Backspace.</summary>
internal static class PagePolygons
{
    /// <summary>How near the first or last corner, in page units, a click closes a polygon or ends connected lines.</summary>
    private const double CloseReach = 6;

    /// <summary>
    /// Adds a corner, or finishes the shape. A click near the first corner closes a polygon or cloud, and a click near the last
    /// corner ends connected lines; a click on another page starts again there.
    /// </summary>
    /// <param name="annotations">The annotation tools.</param>
    /// <param name="drawing">The drawing in progress.</param>
    /// <param name="click">The click.</param>
    /// <param name="kind">The shape.</param>
    internal static void Click(AnnotationsViewModel annotations, PageDrawingState drawing, in SheetPoint click, AnnotationKind kind)
    {
        var corners = drawing.Points;
        if (drawing.Page != click.Sheet)
        {
            drawing.Begin(click.Sheet);
        }

        var at = new PagePoint((float)click.X, (float)click.Y);
        if (corners.Count > 1)
        {
            var end = kind == AnnotationKind.PolyLine ? corners[^1] : corners[0];
            if (click.Repeats > 0 || (Math.Abs(end.X - at.X) <= CloseReach && Math.Abs(end.Y - at.Y) <= CloseReach))
            {
                Finish(annotations, drawing, kind);
                return;
            }
        }

        // The second press of a double click is where the corner it follows already is.
        if (click.Repeats > 0 && corners.Count > 0)
        {
            return;
        }

        corners.Add(at);
        drawing.FreeEnd = null;
    }

    /// <summary>Moves the loose end of the next side with the pointer.</summary>
    /// <param name="drawing">The drawing in progress.</param>
    /// <param name="page">The page under the pointer, or -1.</param>
    /// <param name="at">The point.</param>
    /// <returns><see langword="true"/> when it moved, so the marks need drawing again.</returns>
    internal static bool Follow(PageDrawingState drawing, int page, PagePoint at)
    {
        if (drawing.Points.Count == 0)
        {
            return false;
        }

        drawing.FreeEnd = page == drawing.Page ? at : null;
        return true;
    }

    /// <summary>Finishes the shape with Enter, gives it up with Escape, or takes back its last corner with Backspace.</summary>
    /// <param name="annotations">The annotation tools.</param>
    /// <param name="drawing">The drawing in progress.</param>
    /// <param name="key">The key.</param>
    /// <returns><see langword="true"/> when a shape was being drawn and used the key.</returns>
    internal static bool Handle(AnnotationsViewModel annotations, PageDrawingState drawing, Key key)
    {
        var corners = drawing.Points;
        if (corners.Count == 0 || AnnotationToolKinds.GetPolygonKind(annotations.Tool) is not { } kind || key is not (Key.Enter or Key.Escape or Key.Back))
        {
            return false;
        }

        if (key == Key.Enter)
        {
            Finish(annotations, drawing, kind);
        }
        else if (key == Key.Escape || corners.Count == 1)
        {
            drawing.Clear();
        }
        else
        {
            corners.RemoveAt(corners.Count - 1);
        }

        return true;
    }

    /// <summary>Adds the shape from its corners, when it has enough of them, and starts again.</summary>
    /// <param name="annotations">The annotation tools.</param>
    /// <param name="drawing">The drawing in progress.</param>
    /// <param name="kind">The shape.</param>
    private static void Finish(AnnotationsViewModel annotations, PageDrawingState drawing, AnnotationKind kind)
    {
        _ = drawing.Points.Count > 1 && annotations.AddPolygon(drawing.Page, kind, CollectionsMarshal.AsSpan(drawing.Points));
        drawing.Clear();
    }
}
