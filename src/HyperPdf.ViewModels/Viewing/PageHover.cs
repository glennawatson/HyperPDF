// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPdf.ViewModels.Markup;
using HyperPdf.ViewModels.Reading;
using HyperPresentation.Controls.Sheets;
using HyperPresentation.Core.Input;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Works out the pointer's shape for what is under it, and moves what follows the pointer, such as the loose end of a measurement.</summary>
internal static class PageHover
{
    /// <summary>Follows the pointer over the pages.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="point">The point under it, or a point on no page.</param>
    /// <returns>The pointer's shape.</returns>
    internal static PointerCursor Over(DocumentTabViewModel tab, in SheetPoint point)
    {
        if (tab.TryGetDocument() is not { IsDisposed: false } document)
        {
            return PointerCursor.Arrow;
        }

        var page = point.Sheet < document.PageCount ? point.Sheet : -1;
        var at = new PagePoint((float)point.X, (float)point.Y);
        return OverTask(tab, page, at) ?? OverTool(tab, document, page, at);
    }

    /// <summary>Gets the pointer's shape over a grip.</summary>
    /// <param name="grip">The grip.</param>
    /// <returns>The shape; a corner moves both ways.</returns>
    internal static PointerCursor CursorOf(SheetGrip grip) => grip switch
    {
        SheetGrip.Left or SheetGrip.Right => PointerCursor.ResizeAcross,
        SheetGrip.Top or SheetGrip.Bottom => PointerCursor.ResizeDown,
        _ => PointerCursor.Move,
    };

    /// <summary>Finds the grip of a picked area under a point.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="bounds">The area.</param>
    /// <param name="at">The point.</param>
    /// <returns>The grip, or none.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static SheetGrip GripAt(DocumentTabViewModel tab, in PageRect bounds, PagePoint at) =>
        SheetGrips.At(new(bounds.Left, bounds.Top, bounds.Width, bounds.Height), at.X, at.Y, PageScale.ReachOf(tab));

    /// <summary>Follows the pointer for a task that takes every press: dragging an area, placing a guide or a signature, measuring or editing the page's content.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="page">The page, or -1.</param>
    /// <param name="at">The point.</param>
    /// <returns>The shape, or <see langword="null"/> when no such task is on.</returns>
    private static PointerCursor? OverTask(DocumentTabViewModel tab, int page, PagePoint at)
    {
        if (tab.MeasureIfMade is { IsOn: true } measure)
        {
            if (page >= 0 && measure.MovePoint(page, at))
            {
                tab.RefreshPageMarks();
            }

            return PointerCursor.Cross;
        }

        if (tab.PageTools.PageTool is PageTool.ZoomArea or PageTool.Snapshot || tab.GuidesIfMade is { PlaceVerticalGuide: not null })
        {
            return PointerCursor.Cross;
        }

        if (tab.FillAndSignIfMade?.Placement is not null)
        {
            return PointerCursor.Move;
        }

        return tab.IsEditingContent ? OverContent(tab, page, at) : null;
    }

    /// <summary>Points at the object of the page under the pointer while its content is edited.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="page">The page, or -1.</param>
    /// <param name="at">The point.</param>
    /// <returns>The shape.</returns>
    private static PointerCursor OverContent(DocumentTabViewModel tab, int page, PagePoint at)
    {
        var edit = tab.ContentEdit;
        edit.HoverAt(page, at);
        if (edit.Selected is { } picked && picked.Page == page)
        {
            var grip = GripAt(tab, edit.Group.Length > 0 ? edit.GroupBounds() : picked.Object.Bounds, at);
            if (grip != SheetGrip.None)
            {
                return CursorOf(SheetGrips.Turned(grip, tab.Rotation));
            }
        }

        return edit.Hovered is null ? PointerCursor.Arrow : PointerCursor.Hand;
    }

    /// <summary>Gets the shape for the annotation tool, or for what a click would do with none.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="document">The document.</param>
    /// <param name="page">The page, or -1.</param>
    /// <param name="at">The point.</param>
    /// <returns>The shape.</returns>
    private static PointerCursor OverTool(DocumentTabViewModel tab, IDocument document, int page, PagePoint at)
    {
        var tool = tab.AnnotationsInUse?.Tool ?? AnnotationTool.Select;
        if (PagePolygons.Follow(tab.Drawing, page, at))
        {
            tab.RefreshPageMarks();
        }

        if (page < 0)
        {
            return PointerCursor.Arrow;
        }

        return tool switch
        {
            AnnotationTool.Select => OverPage(tab, document, page, at),
            AnnotationTool.Text => tab.Forms.HitTest(page, at) is null ? PointerCursor.Text : PointerCursor.Hand,
            _ when AnnotationToolKinds.GetMarkupKind(tool) is not null => PageWords.At(document, page, at).Page < 0 ? PointerCursor.Arrow : PointerCursor.Text,
            _ => PointerCursor.Cross,
        };
    }

    /// <summary>Gets the shape with no tool chosen: over a grip of the picked comment, something to click, or text.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="document">The document.</param>
    /// <param name="page">The page.</param>
    /// <param name="at">The point.</param>
    /// <returns>The shape.</returns>
    private static PointerCursor OverPage(DocumentTabViewModel tab, IDocument document, int page, PagePoint at)
    {
        if (tab.PickedAnnotation is { } picked && picked.PageIndex == page && AnnotationRules.CanResize(picked))
        {
            var grip = GripAt(tab, picked.Bounds, at);
            if (grip != SheetGrip.None)
            {
                return CursorOf(SheetGrips.Turned(grip, tab.Rotation));
            }
        }

        // Finding text scans characters, and a hand wins whatever it finds, so it runs only when there is nothing to click.
        if (tab.PageTools.PageTool == PageTool.Hand || IsClickable(tab, document, page, at))
        {
            return PointerCursor.Hand;
        }

        return PageWords.At(document, page, at).Page < 0 ? PointerCursor.Arrow : PointerCursor.Text;
    }

    /// <summary>Gets whether a click would follow a link, fill in a field or open a note.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="document">The document.</param>
    /// <param name="page">The page.</param>
    /// <param name="at">The point.</param>
    /// <returns><see langword="true"/> when it would.</returns>
    private static bool IsClickable(DocumentTabViewModel tab, IDocument document, int page, PagePoint at)
    {
        foreach (var link in tab.PageLinks.Of(document, page))
        {
            if (link.Bounds.Contains(at))
            {
                return true;
            }
        }

        return tab.Forms.HitTest(page, at) is not null || (tab.HasAnnotationsOn(page, tab.PickScratch) && tab.Annotations.IsOverCommentTrigger(page, at));
    }
}
