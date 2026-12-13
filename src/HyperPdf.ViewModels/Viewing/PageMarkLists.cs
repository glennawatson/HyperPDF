// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Geometry;
using HyperPdf.ViewModels.Finding;
using HyperPdf.ViewModels.Reading;
using HyperPresentation.Controls.Sheets;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Collects what the page view marks over the pages: every search match, the match in hand, and the sentence and word read aloud.</summary>
public static class PageMarkLists
{
    /// <summary>Builds the marks of a tab's search and reading aloud; a part not yet used marks nothing.</summary>
    /// <param name="search">The tab's search, or <see langword="null"/> while it is unused.</param>
    /// <param name="reader">The tab's reading aloud, or <see langword="null"/> while it is unused.</param>
    /// <returns>The marks, in page units from each page's top left corner.</returns>
    public static SheetMark[] Build(SearchViewModel? search, ReadAloudViewModel? reader)
    {
        var count = CountFound(search) + CountSpoken(reader);
        if (count == 0)
        {
            return [];
        }

        var marks = new SheetMark[count];
        var next = AddFound(search, marks, 0);
        _ = AddSpoken(reader, marks, next);
        return marks;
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
