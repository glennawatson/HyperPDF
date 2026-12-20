// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Reading;

namespace HyperPdf.ViewModels.Reading;

/// <summary>Makes the heading of each page in Focus Mode.</summary>
internal static class FocusHeadings
{
    /// <summary>The heading level of the words that say where a page starts, the quietest there is, so they never outdo the document's own headings.</summary>
    private const int PageHeadingLevel = 6;

    /// <summary>Makes the words that say where a page starts. Reading aloud from them starts at the page's first paragraph.</summary>
    /// <param name="page">The page.</param>
    /// <param name="opening">The page's first paragraph.</param>
    /// <returns>The heading.</returns>
    internal static FocusBlockViewModel PageHeading(FocusPageViewModel page, FocusBlockViewModel opening) =>
        new(page.PageIndex, new(ReadingBlockKind.Heading, page.Label, [opening.FirstCharacter], opening.Bounds, 0) { Level = PageHeadingLevel }, opening.Offset);
}
