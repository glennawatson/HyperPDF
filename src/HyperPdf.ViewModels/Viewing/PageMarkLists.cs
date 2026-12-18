// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPdf.ViewModels.Finding;
using HyperPdf.ViewModels.Reading;
using HyperPresentation.Controls.Sheets;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>
/// Collects what the page view marks over the pages: every search match, the match in hand, the sentence and word read aloud, and
/// the selected text.
/// </summary>
public static class PageMarkLists
{
    /// <summary>Builds the marks of a tab's search and reading aloud; a part not yet used marks nothing.</summary>
    /// <param name="search">The tab's search, or <see langword="null"/> while it is unused.</param>
    /// <param name="reader">The tab's reading aloud, or <see langword="null"/> while it is unused.</param>
    /// <returns>The marks, in page units from each page's top left corner.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public static SheetMark[] Build(SearchViewModel? search, ReadAloudViewModel? reader) => Build(search, reader, null, null);

    /// <summary>Builds the marks of a tab's search, reading aloud and selected text; a part not yet used marks nothing.</summary>
    /// <param name="search">The tab's search, or <see langword="null"/> while it is unused.</param>
    /// <param name="reader">The tab's reading aloud, or <see langword="null"/> while it is unused.</param>
    /// <param name="selection">The selected text, or <see langword="null"/> for none.</param>
    /// <param name="document">The document the selection is in, or <see langword="null"/> while none is open.</param>
    /// <returns>The marks, in page units from each page's top left corner.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public static SheetMark[] Build(SearchViewModel? search, ReadAloudViewModel? reader, TextSelection? selection, IDocument? document) =>
        Build(search, reader, selection, document, null);

    /// <summary>Builds the marks of a tab's search, reading aloud, selected text and a drawing in progress; a part not yet used marks nothing.</summary>
    /// <param name="search">The tab's search, or <see langword="null"/> while it is unused.</param>
    /// <param name="reader">The tab's reading aloud, or <see langword="null"/> while it is unused.</param>
    /// <param name="selection">The selected text, or <see langword="null"/> for none.</param>
    /// <param name="document">The document the selection is in, or <see langword="null"/> while none is open.</param>
    /// <param name="drawing">A drawing in progress, or <see langword="null"/>: a box being dragged, ink being traced or corners clicked.</param>
    /// <returns>The marks, in page units from each page's top left corner.</returns>
    public static SheetMark[] Build(SearchViewModel? search, ReadAloudViewModel? reader, TextSelection? selection, IDocument? document, PageDrawingState? drawing)
    {
        var drawn = drawing is null ? 0 : PageDrawing.CountMarks(drawing);
        var count = CountFound(search) + CountSpoken(reader) + CountSelected(selection, document) + drawn;
        if (count == 0)
        {
            return [];
        }

        var marks = new SheetMark[count];
        var next = AddFound(search, marks, 0);
        next = AddSpoken(reader, marks, next);
        next = AddSelected(selection, document, marks, next);
        if (drawing is not null)
        {
            _ = PageDrawing.AddMarks(drawing, marks, next);
        }

        return marks;
    }

    /// <summary>Counts the areas of the selected text.</summary>
    /// <param name="selection">The selection, or <see langword="null"/>.</param>
    /// <param name="document">The document, or <see langword="null"/>.</param>
    /// <returns>The count.</returns>
    private static int CountSelected(TextSelection? selection, IDocument? document)
    {
        if (selection is null || document is null || !selection.TryGet(out var start, out var end))
        {
            return 0;
        }

        var count = 0;
        for (var page = start.Page; page <= end.Page; page++)
        {
            count += selection.GetRects(document, page).Count;
        }

        return count;
    }

    /// <summary>Adds the selected text's areas as soft fills.</summary>
    /// <param name="selection">The selection, or <see langword="null"/>.</param>
    /// <param name="document">The document, or <see langword="null"/>.</param>
    /// <param name="marks">The marks being filled.</param>
    /// <param name="next">The first free place.</param>
    /// <returns>The next free place.</returns>
    private static int AddSelected(TextSelection? selection, IDocument? document, SheetMark[] marks, int next)
    {
        if (selection is null || document is null || !selection.TryGet(out var start, out var end))
        {
            return next;
        }

        // The rectangles were worked out and kept while counting, so this reads them again without working them out.
        for (var page = start.Page; page <= end.Page; page++)
        {
            foreach (var area in selection.GetRects(document, page))
            {
                marks[next] = new(page, area.Left, area.Top, area.Width, area.Height, SheetMarkKind.Found);
                next++;
            }
        }

        return next;
    }

    /// <summary>Counts the areas of every search match.</summary>
    /// <param name="search">The search, or <see langword="null"/>.</param>
    /// <returns>The count.</returns>
    private static int CountFound(SearchViewModel? search)
    {
        if (search is null)
        {
            return 0;
        }

        // Matches in bookmarks and comments have no area on a page. The results are read by index, as their enumerator is boxed.
        var results = search.Results;
        var count = 0;
        for (var i = 0; i < results.Count; i++)
        {
            count += results[i].Hit?.Bounds.Length ?? 0;
        }

        return count;
    }

    /// <summary>Counts the areas of the sentence and word read aloud.</summary>
    /// <param name="reader">The reading aloud, or <see langword="null"/>.</param>
    /// <returns>The count.</returns>
    private static int CountSpoken(ReadAloudViewModel? reader) =>
        reader is { SpokenPage: >= 0 } ? reader.SpokenBounds.Length + reader.SpokenWordBounds.Length : 0;

    /// <summary>Adds the search's matches, the one in hand marked as current.</summary>
    /// <param name="search">The search, or <see langword="null"/>.</param>
    /// <param name="marks">The marks being filled.</param>
    /// <param name="next">The first free place.</param>
    /// <returns>The next free place.</returns>
    private static int AddFound(SearchViewModel? search, SheetMark[] marks, int next)
    {
        if (search is null)
        {
            return next;
        }

        var current = search.CurrentHit;
        var results = search.Results;
        for (var i = 0; i < results.Count; i++)
        {
            if (results[i].Hit is not { } hit)
            {
                continue;
            }

            var kind = ReferenceEquals(hit, current) ? SheetMarkKind.Current : SheetMarkKind.Found;
            next = Add(marks, next, hit.Match.PageIndex, hit.Bounds, kind);
        }

        return next;
    }

    /// <summary>Adds the sentence read aloud softly and its word as current.</summary>
    /// <param name="reader">The reading aloud, or <see langword="null"/>.</param>
    /// <param name="marks">The marks being filled.</param>
    /// <param name="next">The first free place.</param>
    /// <returns>The next free place.</returns>
    private static int AddSpoken(ReadAloudViewModel? reader, SheetMark[] marks, int next)
    {
        if (reader is not { SpokenPage: >= 0 and var page })
        {
            return next;
        }

        next = Add(marks, next, page, reader.SpokenBounds, SheetMarkKind.Found);
        return Add(marks, next, page, reader.SpokenWordBounds, SheetMarkKind.Current);
    }

    /// <summary>Adds one mark per area of a page.</summary>
    /// <param name="marks">The marks being filled.</param>
    /// <param name="next">The first free place.</param>
    /// <param name="page">The page.</param>
    /// <param name="areas">The areas, in page units.</param>
    /// <param name="kind">How they are drawn.</param>
    /// <returns>The next free place.</returns>
    private static int Add(SheetMark[] marks, int next, int page, PageRect[] areas, SheetMarkKind kind)
    {
        foreach (var area in areas)
        {
            marks[next] = new(page, area.Left, area.Top, area.Width, area.Height, kind);
            next++;
        }

        return next;
    }
}
