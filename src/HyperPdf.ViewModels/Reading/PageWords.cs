// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;

namespace HyperPdf.ViewModels.Reading;

/// <summary>Finds the character under a point, and selects the word or line round it, or all of a document's text.</summary>
internal static class PageWords
{
    /// <summary>How far from a character, in page units, a point still finds it.</summary>
    private const float Reach = 6F;

    /// <summary>Half of a height.</summary>
    private const float Half = 0.5F;

    /// <summary>The repeats of the third press of a triple click, which selects a line.</summary>
    private const int TripleClick = 2;

    /// <summary>Finds the character under a point.</summary>
    /// <param name="document">The document.</param>
    /// <param name="page">The page, or -1.</param>
    /// <param name="at">The point.</param>
    /// <returns>The character, or a position on page -1 when there is none.</returns>
    internal static CharacterPosition At(IDocument document, int page, PagePoint at)
    {
        if ((uint)page >= (uint)document.PageCount)
        {
            return CaretNavigation.None();
        }

        var index = document.GetCharacterIndexAt(page, at, Reach);
        return index >= 0 ? new(page, index) : CaretNavigation.None();
    }

    /// <summary>Selects the word a double click is on, or the line a triple click is on.</summary>
    /// <param name="selection">The selection.</param>
    /// <param name="document">The document.</param>
    /// <param name="at">The character clicked.</param>
    /// <param name="repeats">How many presses came just before this one.</param>
    /// <param name="scratch">Room for character boxes.</param>
    internal static void Round(TextSelection selection, IDocument document, CharacterPosition at, int repeats, List<PageRect> scratch)
    {
        var isLine = repeats >= TripleClick;
        var line = isLine ? BoxOf(document, at, scratch) : default;
        var first = at.Char;
        var last = at.Char;
        var count = document.GetCharacterCount(at.Page);
        while (first > 0 && IsMore(document, new(at.Page, first - 1), isLine, line, scratch))
        {
            first--;
        }

        while (last < count - 1 && IsMore(document, new(at.Page, last + 1), isLine, line, scratch))
        {
            last++;
        }

        selection.Clear();
        selection.Begin(new(at.Page, first));
        _ = selection.MoveFocus(new(at.Page, last));
    }

    /// <summary>Selects all the text of a document.</summary>
    /// <param name="selection">The selection.</param>
    /// <param name="document">The document.</param>
    /// <returns><see langword="true"/> when the document has text.</returns>
    internal static bool All(TextSelection selection, IDocument document)
    {
        var first = 0;
        while (first < document.PageCount && document.GetCharacterCount(first) == 0)
        {
            first++;
        }

        if (first == document.PageCount)
        {
            return false;
        }

        var last = document.PageCount - 1;
        while (document.GetCharacterCount(last) == 0)
        {
            last--;
        }

        selection.Clear();
        selection.Begin(new(first, 0));
        _ = selection.MoveFocus(new(last, document.GetCharacterCount(last) - 1));
        return true;
    }

    /// <summary>Gets whether the next character along belongs to the same word or line.</summary>
    /// <param name="document">The document.</param>
    /// <param name="next">The character.</param>
    /// <param name="isLine">Whether a line is being selected, and otherwise a word.</param>
    /// <param name="line">The box of the character clicked, for a line.</param>
    /// <param name="scratch">Room for character boxes.</param>
    /// <returns><see langword="true"/> when it does.</returns>
    private static bool IsMore(IDocument document, CharacterPosition next, bool isLine, in PageRect line, List<PageRect> scratch)
    {
        if (document.GetText(next.Page, next.Char, 1) is not [var letter, ..] || letter is '\r' or '\n')
        {
            return false;
        }

        if (!isLine)
        {
            return char.IsLetterOrDigit(letter) || char.IsSurrogate(letter) || letter is '\'' or '’';
        }

        // A space has no box of its own in some documents, and belongs to the line it is in.
        var box = BoxOf(document, next, scratch);
        var middle = box.Top + (box.Height * Half);
        return box.Height <= 0 || (middle >= line.Top && middle <= line.Bottom);
    }

    /// <summary>Gets a character's box.</summary>
    /// <param name="document">The document.</param>
    /// <param name="at">The character.</param>
    /// <param name="scratch">Room for character boxes.</param>
    /// <returns>The box, which is empty when it has none.</returns>
    private static PageRect BoxOf(IDocument document, CharacterPosition at, List<PageRect> scratch)
    {
        scratch.Clear();
        document.GetTextBounds(at.Page, at.Char, 1, scratch);
        return scratch.Count > 0 ? scratch[0] : default;
    }
}
