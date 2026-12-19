// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPdf.ViewModels.Finding;
using HyperPdf.ViewModels.Reading;
using HyperPresentation.Controls.Sheets;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>
/// Collects what the page view marks over the pages: search matches, the sentence and word read aloud, the selected text, and what
/// the tool in use shows. A part not yet used marks nothing and is not made to find that out.
/// </summary>
internal static class PageMarkLists
{
    /// <summary>How far above and below the sentence read aloud the page stays clear, in page units.</summary>
    private const float ClearMargin = 5;

    /// <summary>Collects every mark of a tab.</summary>
    /// <param name="tab">The tab.</param>
    /// <returns>The marks, in page units from each page's top left corner; another list than the last time, so the view sees the change.</returns>
    internal static IReadOnlyList<SheetMark> Collect(DocumentTabViewModel tab)
    {
        var buffers = tab.MarkBuffers;
        if (buffers.IsStale)
        {
            buffers.IsStale = false;
            buffers.Settled.Clear();
            AddFound(buffers.Settled, tab.SearchIfMade);
            PageToolMarks.AddSettled(buffers.Settled, tab);
        }

        var marks = buffers.Next();
        marks.AddRange(buffers.Settled);
        AddSpoken(marks, tab.ReadAloudIfMade);
        AddSelected(marks, tab.Selection, tab.TryGetDocument());
        PageToolMarks.AddLive(marks, tab);

        // An empty collection expression would take the type of the marks here, and make a new list each time.
        return marks.Count == 0 ? Array.Empty<SheetMark>() : marks;
    }

    /// <summary>Adds the search's matches, the one in hand marked as current.</summary>
    /// <param name="marks">The marks being collected.</param>
    /// <param name="search">The search, or <see langword="null"/>.</param>
    internal static void AddFound(List<SheetMark> marks, SearchViewModel? search)
    {
        if (search is null)
        {
            return;
        }

        // Matches in bookmarks and comments have no area on a page. The results are read by index, as their enumerator is boxed.
        var current = search.CurrentHit;
        var results = search.Results;
        for (var i = 0; i < results.Count; i++)
        {
            if (results[i].Hit is { } hit)
            {
                Add(marks, hit.Match.PageIndex, hit.Bounds, ReferenceEquals(hit, current) ? SheetMarkKind.Current : SheetMarkKind.Found);
            }
        }
    }

    /// <summary>Adds the selected text's areas as soft fills.</summary>
    /// <param name="marks">The marks being collected.</param>
    /// <param name="selection">The selection.</param>
    /// <param name="document">The document, or <see langword="null"/>.</param>
    internal static void AddSelected(List<SheetMark> marks, TextSelection selection, IDocument? document)
    {
        if (document is null || !selection.TryGet(out var start, out var end))
        {
            return;
        }

        for (var page = start.Page; page <= end.Page; page++)
        {
            foreach (var area in selection.GetRects(document, page))
            {
                marks.Add(Over(page, area, SheetMarkKind.Found));
            }
        }
    }

    /// <summary>Makes a mark that covers an area of a page.</summary>
    /// <param name="page">The page.</param>
    /// <param name="area">The area, in page units.</param>
    /// <param name="kind">How it is drawn.</param>
    /// <returns>The mark.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static SheetMark Over(int page, in PageRect area, SheetMarkKind kind) => new(page, area.Left, area.Top, area.Width, area.Height, kind);

    /// <summary>
    /// Adds the sentence read aloud softly and a line under its word, so the marks stay quiet, and dims everything but a band round the
    /// sentence when the reader asked for that.
    /// </summary>
    /// <param name="marks">The marks being collected.</param>
    /// <param name="reader">The reading aloud, or <see langword="null"/>.</param>
    private static void AddSpoken(List<SheetMark> marks, ReadAloudViewModel? reader)
    {
        if (reader is not { SpokenPage: >= 0 and var page, SpokenBounds: { Length: > 0 } sentence })
        {
            return;
        }

        if (reader.DimRest)
        {
            var band = sentence[0];
            for (var i = 1; i < sentence.Length; i++)
            {
                band = band.Union(sentence[i]);
            }

            marks.Add(new(page, 0, band.Top - ClearMargin, float.MaxValue, band.Height + ClearMargin + ClearMargin, SheetMarkKind.Surround));
        }

        Add(marks, page, sentence, SheetMarkKind.Found);
        Add(marks, page, reader.SpokenWordBounds, SheetMarkKind.Underline);
    }

    /// <summary>Adds one mark per area of a page.</summary>
    /// <param name="marks">The marks being collected.</param>
    /// <param name="page">The page.</param>
    /// <param name="areas">The areas, in page units.</param>
    /// <param name="kind">How they are drawn.</param>
    private static void Add(List<SheetMark> marks, int page, PageRect[] areas, SheetMarkKind kind)
    {
        foreach (var area in areas)
        {
            marks.Add(Over(page, area, kind));
        }
    }
}
