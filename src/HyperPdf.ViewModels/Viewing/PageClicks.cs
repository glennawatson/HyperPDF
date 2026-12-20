// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPdf.ViewModels.Dialogs;
using HyperPdf.ViewModels.Markup;
using HyperPdf.ViewModels.Reading;
using HyperPresentation.Controls.Sheets;
using HyperPresentation.Core.Input;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>What a click on the pages does: the task in hand takes it first, then the annotation tool, then comments, form fields, links and text.</summary>
internal static class PageClicks
{
    /// <summary>The modifiers that add to what is picked.</summary>
    private const KeyModifiers Adding = KeyModifiers.Shift | KeyModifiers.Control;

    /// <summary>Acts on a click.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="document">The document.</param>
    /// <param name="point">The point clicked, or a point on no page.</param>
    internal static void Click(DocumentTabViewModel tab, IDocument document, in SheetPoint point)
    {
        var page = point.Sheet < document.PageCount ? point.Sheet : -1;
        var at = new PagePoint((float)point.X, (float)point.Y);
        if (page < 0)
        {
            tab.Selection.Clear();
            Unpick(tab);
            return;
        }

        if (Task(tab, page, at, point) || Draw(tab, page, at, point) || Comment(tab, page, at, point.Repeats > 0) || FieldOrLink(tab, document, page, at))
        {
            return;
        }

        Text(tab, document, page, at, point);
    }

    /// <summary>Presses what is at a point as someone who cannot see the page asks to, whatever task is in hand: a field, a link or a comment.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="document">The document.</param>
    /// <param name="page">The page.</param>
    /// <param name="at">The point.</param>
    /// <returns><see langword="true"/> when there was something to press.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool Press(DocumentTabViewModel tab, IDocument document, int page, PagePoint at) =>
        FieldOrLink(tab, document, page, at) || Comment(tab, page, at, true);

    /// <summary>Gives a click to a task that takes every one: placing a guide or a signature, measuring, editing the page's content, or picking a tag.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="page">The page.</param>
    /// <param name="at">The point.</param>
    /// <param name="point">The click.</param>
    /// <returns><see langword="true"/> when a task took it.</returns>
    private static bool Task(DocumentTabViewModel tab, int page, PagePoint at, in SheetPoint point)
    {
        if (tab.GuidesIfMade?.PlaceGuide(page, at) == true)
        {
            return true;
        }

        if (tab.MeasureIfMade is { IsOn: true } measure)
        {
            if (point.Repeats > 0)
            {
                measure.Finish();
            }
            else
            {
                measure.AddPoint(page, at);
            }

            return true;
        }

        if (tab.FillAndSignIfMade is { Placement: not null } placing)
        {
            return placing.MoveTo(page, at);
        }

        if (tab.IsEditingContent)
        {
            var edit = tab.ContentEdit;
            edit.Track((point.Held & Adding) != 0 && point.Repeats == 0 ? edit.ExtendPick(page, at) : edit.Press(page, at, point.Repeats > 0));
            return true;
        }

        return tab.TagsIfMade is { ShowReadingOrder: true } tags && tags.SelectReadingRegion(page, at);
    }

    /// <summary>Gives a click to the annotation tool. A form field is filled in before the Text tool writes over it.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="page">The page.</param>
    /// <param name="at">The point.</param>
    /// <param name="point">The click.</param>
    /// <returns><see langword="true"/> when a tool took it.</returns>
    private static bool Draw(DocumentTabViewModel tab, int page, PagePoint at, in SheetPoint point)
    {
        if (tab.AnnotationsInUse is not { } annotations || annotations.Tool == AnnotationTool.Select)
        {
            return false;
        }

        return (annotations.Tool == AnnotationTool.Text && Field(tab, page, at)) || PageDrawing.Click(annotations, tab.Drawing, point);
    }

    /// <summary>
    /// Picks the comment under a click. A badge, a note or a comment with something written opens to be read and answered, a double
    /// click opens any comment or retypes a text box, and a click on no comment lets the picked one go.
    /// </summary>
    /// <param name="tab">The tab.</param>
    /// <param name="page">The page.</param>
    /// <param name="at">The point.</param>
    /// <param name="isDouble">Whether the click was a double click.</param>
    /// <returns><see langword="true"/> when a comment was under it.</returns>
    private static bool Comment(DocumentTabViewModel tab, int page, PagePoint at, bool isDouble)
    {
        // The tools are made only for a page that has comments.
        if (!tab.HasAnnotationsOn(page, tab.PickScratch))
        {
            Unpick(tab);
            return false;
        }

        var annotations = tab.Annotations;
        if (annotations.HitTestCommentBadge(page, at) is { } badge)
        {
            return annotations.OpenBubble(badge);
        }

        if (annotations.HitTest(page, at) is not { } hit)
        {
            Unpick(tab);
            return false;
        }

        annotations.Select(hit);
        if (hit.Kind == AnnotationKind.TextBox)
        {
            _ = isDouble && annotations.EditText(hit);
            return true;
        }

        if (isDouble || hit.Kind == AnnotationKind.Note || hit.Contents.Length > 0)
        {
            _ = CommentBubbleMixins.CanShowBubble(hit) && annotations.OpenBubble(hit);
        }

        return true;
    }

    /// <summary>Fills in the form field under a click, or follows the link there.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="document">The document.</param>
    /// <param name="page">The page.</param>
    /// <param name="at">The point.</param>
    /// <returns><see langword="true"/> when there was one.</returns>
    private static bool FieldOrLink(DocumentTabViewModel tab, IDocument document, int page, PagePoint at)
    {
        if (Field(tab, page, at))
        {
            return true;
        }

        if (PointMenus.LinkAt(document, page, at) is not { } link)
        {
            return false;
        }

        tab.Navigate(link.Target);
        return true;
    }

    /// <summary>Fills in the form field under a point.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="page">The page.</param>
    /// <param name="at">The point.</param>
    /// <returns><see langword="true"/> when there was one that can be filled in.</returns>
    private static bool Field(DocumentTabViewModel tab, int page, PagePoint at) =>
        tab.Forms.HitTest(page, at) is { } field && tab.Forms.Activate(field);

    /// <summary>
    /// Chooses text: a double click selects a word and a triple click its line, Shift extends the selection to the click, and a plain
    /// click lets the selection go and starts the next one there.
    /// </summary>
    /// <param name="tab">The tab.</param>
    /// <param name="document">The document.</param>
    /// <param name="page">The page.</param>
    /// <param name="at">The point.</param>
    /// <param name="point">The click.</param>
    private static void Text(DocumentTabViewModel tab, IDocument document, int page, PagePoint at, in SheetPoint point)
    {
        var selection = tab.Selection;
        var target = PageWords.At(document, page, at);
        if (target.Page < 0 || tab.PageTools.PageTool != PageTool.SelectText)
        {
            selection.Clear();
            return;
        }

        if (point.Repeats > 0)
        {
            PageWords.Round(selection, document, target, point.Repeats, tab.CaretScratch);
        }
        else if ((point.Held & KeyModifiers.Shift) != 0 && Start(tab) is { Page: >= 0 } start)
        {
            selection.Clear();
            selection.Begin(start);
            _ = selection.MoveFocus(target);
        }
        else
        {
            selection.Clear();
            selection.Begin(target);
        }

        PageCaret.Place(tab, target);
    }

    /// <summary>Gets where a Shift click extends the selection from: where it started, or the text cursor.</summary>
    /// <param name="tab">The tab.</param>
    /// <returns>The character, or one on page -1.</returns>
    private static CharacterPosition Start(DocumentTabViewModel tab)
    {
        var anchor = tab.Selection.Anchor;
        return anchor.Page >= 0 ? anchor : tab.Caret;
    }

    /// <summary>Lets go of the picked comment and closes its note.</summary>
    /// <param name="tab">The tab.</param>
    private static void Unpick(DocumentTabViewModel tab)
    {
        if (tab.AnnotationsInUse is not { } annotations)
        {
            return;
        }

        annotations.CloseBubble();
        annotations.Select(null);
    }
}
