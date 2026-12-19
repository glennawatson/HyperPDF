// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPdf.ViewModels.Reading;
using HyperPresentation.Core.Input;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Moves the text cursor of caret mode through a document with the arrow keys, and keeps it in view.</summary>
internal static class PageCaret
{
    /// <summary>Puts the cursor at the first character of the current page or later, unless it is on a page already.</summary>
    /// <param name="tab">The tab.</param>
    internal static void Start(DocumentTabViewModel tab)
    {
        if (tab.TryGetDocument() is not { } document || (tab.Caret.Page >= 0 && tab.Caret.Page < document.PageCount))
        {
            return;
        }

        tab.Caret = CaretNavigation.None();
        for (var page = Math.Max(0, tab.CurrentPageIndex); page < document.PageCount; page++)
        {
            if (document.GetCharacterCount(page) == 0)
            {
                continue;
            }

            tab.Caret = new(page, 0);
            return;
        }
    }

    /// <summary>Puts the cursor where the reader clicked.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="at">The character clicked.</param>
    internal static void Place(DocumentTabViewModel tab, CharacterPosition at)
    {
        if (tab.IsCaretMode && at.Page >= 0)
        {
            tab.Caret = at;
        }
    }

    /// <summary>Moves the cursor where a screen reader asks for it, and shows it, as it would otherwise move unseen.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="at">The character.</param>
    internal static void MoveTo(DocumentTabViewModel tab, CharacterPosition at)
    {
        tab.Selection.Clear();
        tab.Caret = at;
        tab.IsCaretMode = true;
        if (TryGetBounds(tab, out var glyph))
        {
            tab.Surface.Follow(at.Page, glyph);
        }

        tab.RefreshPageMarks();
    }

    /// <summary>Handles an arrow key in caret mode, which selects text with Shift held.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="key">The key.</param>
    /// <param name="held">The modifiers held.</param>
    /// <returns><see langword="true"/> when the key was used.</returns>
    internal static bool Handle(DocumentTabViewModel tab, Key key, KeyModifiers held)
    {
        if (!tab.IsCaretMode || key is not (>= Key.Left and <= Key.Down) || (held & ~KeyModifiers.Shift) != 0 || tab.TryGetDocument() is not { } document)
        {
            return false;
        }

        Start(tab);
        var caret = tab.Caret;
        if (caret.Page < 0)
        {
            return false;
        }

        var next = Next(document, caret, key, tab.CaretScratch);
        if (next.Page < 0)
        {
            // The cursor is at the end of the document, and the key still belongs to it.
            return true;
        }

        tab.Selection.MoveCaret(caret, next, held == KeyModifiers.Shift);
        tab.Caret = next;
        if (TryGetBounds(tab, out var glyph))
        {
            tab.Surface.Follow(next.Page, glyph);
        }

        tab.RefreshPageMarks();
        return true;
    }

    /// <summary>Gets the box of the character the cursor is before.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="bounds">The box, in page units.</param>
    /// <returns><see langword="true"/> when the cursor is on a character.</returns>
    internal static bool TryGetBounds(DocumentTabViewModel tab, out PageRect bounds)
    {
        bounds = default;
        var caret = tab.Caret;
        if (caret.Page < 0 || tab.TryGetDocument() is not { } document || caret.Page >= document.PageCount)
        {
            return false;
        }

        var scratch = tab.CaretScratch;
        scratch.Clear();
        document.GetTextBounds(caret.Page, caret.Char, 1, scratch);
        if (scratch.Count == 0)
        {
            return false;
        }

        bounds = scratch[0];
        return true;
    }

    /// <summary>Works out where an arrow key moves the cursor.</summary>
    /// <param name="document">The document.</param>
    /// <param name="from">Where it is.</param>
    /// <param name="key">The arrow key.</param>
    /// <param name="scratch">Room for character boxes.</param>
    /// <returns>The new position, or one on page -1 at either end of the document.</returns>
    private static CharacterPosition Next(IDocument document, CharacterPosition from, Key key, List<PageRect> scratch) => key switch
    {
        Key.Right => CaretNavigation.Step(document, from, 1),
        Key.Left => CaretNavigation.Step(document, from, -1),
        Key.Down => CaretNavigation.StepLine(document, from, 1, scratch),
        _ => CaretNavigation.StepLine(document, from, -1, scratch),
    };
}
