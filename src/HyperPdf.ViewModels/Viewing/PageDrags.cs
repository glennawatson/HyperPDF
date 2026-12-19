// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Geometry;
using HyperPdf.ViewModels.Markup;
using HyperPresentation.Controls.Sheets;
using HyperPresentation.Core.Input;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>What a drag does for a task that takes every one: placing a signature, measuring a distance, or editing the page's content.</summary>
internal static class PageDrags
{
    /// <summary>Gives a drag to the task in hand.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="span">The span dragged.</param>
    /// <param name="isFirst">Whether the drag has just started.</param>
    /// <returns><see langword="true"/> when a task took it.</returns>
    internal static bool Task(DocumentTabViewModel tab, in SheetSpan span, bool isFirst)
    {
        var to = new PagePoint((float)span.End.X, (float)span.End.Y);
        if (tab.FillAndSignIfMade is { Placement: not null } placing)
        {
            _ = span.End.IsOnSheet && placing.MoveTo(span.End.Sheet, to);
            return true;
        }

        if (tab.MeasureIfMade is { IsOn: true } measure)
        {
            MeasureBetween(measure, span, isFirst, to);
            return true;
        }

        if (!tab.IsEditingContent)
        {
            return false;
        }

        Edit(tab, span, isFirst, to);
        return true;
    }

    /// <summary>Measures from where a drag starts to where it ends.</summary>
    /// <param name="measure">The measuring.</param>
    /// <param name="span">The span dragged.</param>
    /// <param name="isFirst">Whether the drag has just started.</param>
    /// <param name="to">Where it is now.</param>
    private static void MeasureBetween(MeasureViewModel measure, in SheetSpan span, bool isFirst, PagePoint to)
    {
        if (isFirst && span.Start.IsOnSheet)
        {
            measure.AddPoint(span.Start.Sheet, new((float)span.Start.X, (float)span.Start.Y));
        }

        if (span.End.Sheet != measure.Page || !span.End.IsOnSheet)
        {
            return;
        }

        if (span.IsFinished)
        {
            measure.AddPoint(span.End.Sheet, to);
        }
        else
        {
            _ = measure.MovePoint(span.End.Sheet, to);
        }
    }

    /// <summary>Resizes the picked object by a grip, or moves the one under the start of the drag, which is picked first.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="span">The span dragged.</param>
    /// <param name="isFirst">Whether the drag has just started.</param>
    /// <param name="to">Where it is now.</param>
    private static void Edit(DocumentTabViewModel tab, in SheetSpan span, bool isFirst, PagePoint to)
    {
        var edit = tab.ContentEdit;
        var page = span.Start.Sheet;
        if (isFirst)
        {
            var from = new PagePoint((float)span.Start.X, (float)span.Start.Y);
            if (!edit.BeginResize(page, from, PageScale.ReachOf(tab)) && !edit.BeginDrag(page, from))
            {
                edit.Track(edit.Press(page, from, false));
                _ = edit.BeginDrag(page, from);
            }
        }

        if (span.End.Sheet == page)
        {
            edit.ResizeTo(to, (span.End.Held & KeyModifiers.Shift) != 0);
            edit.DragTo(to, PageScale.Of(tab));
        }

        _ = span.IsFinished && (edit.EndResize() || edit.EndDrag());
    }
}
