// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Search;
using HyperPdfLibrary.Text;

namespace HyperPdf.Engine;

/// <summary>Searches locally indexed page text with the PDF engine's usual word and accent rules.</summary>
public static class HyperPdfIndexedText
{
    /// <summary>Searches stored page strings for the query.</summary>
    /// <param name="path">The original PDF path.</param>
    /// <param name="pages">Extracted text in page order.</param>
    /// <param name="query">The words to find.</param>
    /// <param name="options">The folder-search matching options.</param>
    /// <param name="maximum">The most matches to keep.</param>
    /// <param name="token">Stops the search.</param>
    /// <returns>The matches in page order.</returns>
    public static FolderSearchFile Search(string path, string[] pages, string query, SearchOptions options, int maximum, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(pages);
        ArgumentException.ThrowIfNullOrEmpty(query);
        ArgumentOutOfRangeException.ThrowIfNegative(maximum);
        token.ThrowIfCancellationRequested();
        var prepared = PdfTextQuery.Create(query, HyperPdfText.ToLibraryOptions(options));
        if (prepared.IsEmpty)
        {
            return new(path, [], null, false);
        }

        var search = new IndexedFind(maximum, token);
        for (var page = 0; page < pages.Length && !search.More; page++)
        {
            token.ThrowIfCancellationRequested();
            search.PageIndex = page;
            search.Text = pages[page] ?? string.Empty;
            prepared.FindIn(search.Text, search, static (state, first, last) => state.Add(first, last));
        }

        return new(path, [.. search.Matches], null, search.More);
    }

    /// <summary>Collects one indexed file's hits without retaining the query or source pages.</summary>
    /// <param name="maximum">The most matches to keep.</param>
    /// <param name="token">Stops searching.</param>
    [DebuggerDisplay("IndexedFind: page {PageIndex}, {Matches.Count} matches")]
    private sealed class IndexedFind(int maximum, CancellationToken token)
    {
        /// <summary>Gets or sets the page being searched.</summary>
        internal int PageIndex { get; set; }

        /// <summary>Gets or sets the text of the current page.</summary>
        internal string Text { get; set; } = string.Empty;

        /// <summary>Gets the matches so far.</summary>
        internal List<FolderSearchMatch> Matches { get; } = [];

        /// <summary>Gets whether the limit left out matches.</summary>
        internal bool More { get; private set; }

        /// <summary>Adds a match within the current page text.</summary>
        /// <param name="first">The first matching character.</param>
        /// <param name="last">The last matching character.</param>
        internal void Add(int first, int last)
        {
            token.ThrowIfCancellationRequested();
            if (Matches.Count < maximum)
            {
                Matches.Add(FolderSearch.DescribeMatch(Text, new(PageIndex, first, last - first + 1)));
            }
            else
            {
                More = true;
            }
        }
    }
}
