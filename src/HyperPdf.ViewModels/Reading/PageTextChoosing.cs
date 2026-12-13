// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPresentation.Controls.Sheets;

namespace HyperPdf.ViewModels.Reading;

/// <summary>Turns a span dragged over the pages into selected text, from the character under its start to the one under its end.</summary>
public static class PageTextChoosing
{
    /// <summary>How far from a character, in page units, a point still finds it.</summary>
    private const float Reach = 6F;

    /// <summary>Moves a selection to follow a drag. A drag that starts on no character selects nothing; an end on no character keeps the last end.</summary>
    /// <param name="selection">The selection.</param>
    /// <param name="document">The document.</param>
    /// <param name="span">The span dragged.</param>
    /// <returns><see langword="true"/> when the selection changed.</returns>
    public static bool Follow(TextSelection selection, IDocument document, SheetSpan span)
    {
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(document);
        var start = CharacterAt(document, span.Start);
        if (start.Page < 0)
        {
            var had = selection.Anchor.Page >= 0;
            selection.Clear();
            return had;
        }

        var began = selection.Anchor != start;
        if (began)
        {
            selection.Clear();
            selection.Begin(start);
        }

        var end = CharacterAt(document, span.End);
        return (end.Page >= 0 && selection.MoveFocus(end)) || began;
    }

    /// <summary>Finds the character under a point on a page.</summary>
    /// <param name="document">The document.</param>
    /// <param name="point">The point.</param>
    /// <returns>The character, or a position on page -1 when there is none.</returns>
    private static CharacterPosition CharacterAt(IDocument document, SheetPoint point)
    {
        if (!point.IsOnSheet || point.Sheet >= document.PageCount)
        {
            return CaretNavigation.None();
        }

        var index = document.GetCharacterIndexAt(point.Sheet, new((float)point.X, (float)point.Y), Reach);
        return index >= 0 ? new(point.Sheet, index) : CaretNavigation.None();
    }
}
