// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Geometry;
using HyperPdf.Core.Layout;

namespace HyperPdf.Presentation.Canvas;

/// <summary>Draws optional rulers, guides and the alignment grid in page coordinates.</summary>
public static class CanvasLayoutGuideMixins
{
    /// <summary>The smallest useful gap between visible grid lines, in screen pixels.</summary>
    private const double MinimumGridPixels = 8;

    /// <summary>The longest series of grid lines displayed along one axis.</summary>
    private const int GridLineLimit = 160;

    /// <summary>The interval between short ruler ticks, in page points.</summary>
    private const int SmallTickInterval = 12;

    /// <summary>The screen space needed between ruler labels.</summary>
    private const double MinimumLabelPixels = 52;

    /// <summary>The screen length of a labelled ruler tick.</summary>
    private const double LabelTickPixels = 10;

    /// <summary>The screen length of a small ruler tick.</summary>
    private const double ShortTickPixels = 4;

    /// <summary>Adds layout overlays to the canvas.</summary>
    /// <param name="state">The open canvas.</param>
    extension(PageCanvasState state)
    {
        /// <summary>Draws the aids on the pages in view.</summary>
        /// <param name="painter">The toolkit's painter.</param>
        /// <param name="tab">The document tab.</param>
        /// <param name="viewport">The current scroll area.</param>
        public void DrawLayoutGuides(IOverlayPainter painter, DocumentTabViewModel tab, in LayoutRect viewport)
        {
            if (tab.GuidesIfMade is not { } guides || (!guides.ShowGrid && !guides.ShowRulers && !guides.HasGuides))
            {
                return;
            }

            state.Layout.GetVisiblePages(viewport.X, viewport.Right, viewport.Y, viewport.Bottom, out var first, out var last);
            for (var page = first; page >= 0 && page <= last && page < state.Sizes.Length; page++)
            {
                var transform = new PageTransform(state.Layout.GetPageBounds(page), state.Sizes[page], tab.Rotation, state.Layout.Options.Scale);
                DrawPage(painter, transform, guides, page);
            }
        }
    }

    /// <summary>Draws one page's grid, guides and rulers.</summary>
    /// <param name="painter">The canvas painter.</param>
    /// <param name="page">The page's transform.</param>
    /// <param name="guides">The tab's display choices.</param>
    /// <param name="pageIndex">The page being drawn.</param>
    private static void DrawPage(IOverlayPainter painter, in PageTransform page, PageGuidesViewModel guides, int pageIndex)
    {
        if (page.Scale <= 0)
        {
            return;
        }

        if (guides.ShowGrid)
        {
            DrawGridAxis(painter, page, guides.GridSpacing, true);
            DrawGridAxis(painter, page, guides.GridSpacing, false);
        }

        var lines = guides.GetPageGuides(pageIndex);
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            DrawAcross(painter, page, line.Vertical, line.Points, OverlayInk.LayoutGuide);
        }

        if (!guides.ShowRulers)
        {
            return;
        }

        DrawRuler(painter, page, guides, true);
        DrawRuler(painter, page, guides, false);
    }

    /// <summary>Draws grid lines far enough apart to read at the current zoom.</summary>
    /// <param name="painter">The canvas painter.</param>
    /// <param name="page">The page's transform.</param>
    /// <param name="spacing">The chosen spacing in page points.</param>
    /// <param name="vertical">Whether to draw vertical lines.</param>
    private static void DrawGridAxis(IOverlayPainter painter, in PageTransform page, int spacing, bool vertical)
    {
        var extent = vertical ? page.Size.Width : page.Size.Height;
        var minimum = Math.Max(MinimumGridPixels / page.Scale, extent / GridLineLimit);
        var step = spacing * Math.Max(1F, (float)Math.Ceiling(minimum / spacing));
        for (var position = step; position < extent; position += step)
        {
            DrawAcross(painter, page, vertical, position, OverlayInk.LayoutGrid);
        }
    }

    /// <summary>Draws one line across the page.</summary>
    /// <param name="painter">The canvas painter.</param>
    /// <param name="page">The page's transform.</param>
    /// <param name="vertical">Whether the line is vertical.</param>
    /// <param name="position">Its position in page points.</param>
    /// <param name="ink">The line's ink.</param>
    private static void DrawAcross(IOverlayPainter painter, in PageTransform page, bool vertical, float position, OverlayInk ink)
    {
        var from = vertical ? new PagePoint(position, 0) : new PagePoint(0, position);
        var to = vertical ? new PagePoint(position, page.Size.Height) : new PagePoint(page.Size.Width, position);
        painter.DrawLine(ink, page.MapToCanvas(from), page.MapToCanvas(to));
    }

    /// <summary>Draws the ruler on the upper or left edge in page coordinates.</summary>
    /// <param name="painter">The canvas painter.</param>
    /// <param name="page">The page's transform.</param>
    /// <param name="guides">Provides the prepared labels.</param>
    /// <param name="horizontal">Whether to mark the top edge.</param>
    private static void DrawRuler(IOverlayPainter painter, in PageTransform page, PageGuidesViewModel guides, bool horizontal)
    {
        var extent = horizontal ? page.Size.Width : page.Size.Height;
        var needed = Math.Max(MinimumLabelPixels / page.Scale, extent / GridLineLimit);
        var labels = Math.Max(1F, (float)Math.Ceiling(needed / PageGuidesViewModel.LabelInterval));
        var labelStep = labels * PageGuidesViewModel.LabelInterval;
        var minor = SmallTickInterval * page.Scale >= MinimumGridPixels && extent / SmallTickInterval <= GridLineLimit;
        var step = minor ? SmallTickInterval : labelStep;
        for (var position = 0F; position < extent; position += step)
        {
            DrawTick(painter, page, guides, horizontal, position, position % labelStep == 0F);
        }
    }

    /// <summary>Draws the tick and, for a major tick, its point distance.</summary>
    /// <param name="painter">The canvas painter.</param>
    /// <param name="page">The page's transform.</param>
    /// <param name="guides">Provides the prepared labels.</param>
    /// <param name="horizontal">Whether to mark the top edge.</param>
    /// <param name="position">The distance from the start of the ruler.</param>
    /// <param name="major">Whether to label this tick.</param>
    private static void DrawTick(IOverlayPainter painter, in PageTransform page, PageGuidesViewModel guides, bool horizontal, float position, bool major)
    {
        var length = (float)((major ? LabelTickPixels : ShortTickPixels) / page.Scale);
        var from = page.MapToCanvas(horizontal ? new PagePoint(position, 0) : new PagePoint(0, position));
        var to = page.MapToCanvas(horizontal ? new PagePoint(position, length) : new PagePoint(length, position));
        painter.DrawLine(OverlayInk.LayoutRuler, from, to);
        if (major && guides.Label((int)position / PageGuidesViewModel.LabelInterval) is { Length: > 0 } label)
        {
            painter.DrawLabel(OverlayInk.LayoutRuler, label, to);
        }
    }
}
