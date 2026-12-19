// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPdfLibrary.Comparison;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.Rendering;
using HyperPdfLibrary.Structure.Tagged;

namespace HyperPdf.Engine;

/// <summary>Turns the library's comparison of two documents into the report the app shows.</summary>
internal static class DocumentComparisons
{
    /// <summary>The minimum share of changed pixels required to list a page whose words and rotation match.</summary>
    private const double MinimumLookChange = 0.002;

    /// <summary>Adapts a library comparison result to the viewer's report.</summary>
    /// <param name="before">The open document.</param>
    /// <param name="after">The compared document.</param>
    /// <param name="result">The library comparison result.</param>
    /// <returns>The adapted report.</returns>
    internal static DocumentComparisonReport ToReport(HyperPdfDocument before, HyperPdfDocument after, PdfComparisonResult result)
    {
        var aligned = NormalizeDuplicateInsertions(before, after, result.Pages);
        var pages = new List<DocumentPageDifference>();
        foreach (var page in aligned)
        {
            if (ToPageDifference(before, after, page) is { } difference)
            {
                pages.Add(difference);
            }
        }

        var metadata = new DocumentMetadataDifference[result.MetadataChanges.Count];
        for (var i = 0; i < metadata.Length; i++)
        {
            var change = result.MetadataChanges[i];
            metadata[i] = new(change.Field, change.Before, change.After);
        }

        return new(pages, metadata);
    }

    /// <summary>Shifts an insertion past adjacent identical unchanged pages so appended duplicate pages report at the end of the run.</summary>
    /// <param name="before">The open document.</param>
    /// <param name="after">The compared document.</param>
    /// <param name="source">The aligned pages from the library.</param>
    /// <returns>The normalized page list.</returns>
    private static List<PdfPageComparison> NormalizeDuplicateInsertions(HyperPdfDocument before, HyperPdfDocument after, IReadOnlyList<PdfPageComparison> source)
    {
        var aligned = new List<PdfPageComparison>(source);
        for (var i = 0; i + 1 < aligned.Count; i++)
        {
            var current = aligned[i];
            var next = aligned[i + 1];
            if (current.Kind != PdfPageChangeKind.Inserted
                || next is not { Kind: PdfPageChangeKind.Unchanged, HasTextChanges: false, HasVisualChanges: false, RotationChanged: false }
                || current.AfterIndex < 0
                || !PagesMatchTextAndSize(before, next.BeforeIndex, after, current.AfterIndex))
            {
                continue;
            }

            aligned[i] = next with { AfterIndex = current.AfterIndex };
            aligned[i + 1] = current with { AfterIndex = next.AfterIndex };
        }

        return aligned;
    }

    /// <summary>Checks whether two pages have identical text and dimensions.</summary>
    /// <param name="before">The first document.</param>
    /// <param name="beforePage">The first page index.</param>
    /// <param name="after">The second document.</param>
    /// <param name="afterPage">The second page index.</param>
    /// <returns><see langword="true"/> when text and page size match.</returns>
    private static bool PagesMatchTextAndSize(HyperPdfDocument before, int beforePage, HyperPdfDocument after, int afterPage)
    {
        if (before.GetPageSize(beforePage) != after.GetPageSize(afterPage))
        {
            return false;
        }

        var firstText = before.GetText(beforePage, 0, before.GetCharacterCount(beforePage));
        var secondText = after.GetText(afterPage, 0, after.GetCharacterCount(afterPage));
        return string.Equals(firstText, secondText, StringComparison.Ordinal);
    }

    /// <summary>Maps one compared page, filtering out unchanged pages and sub-threshold smoothing differences.</summary>
    /// <param name="before">The open document.</param>
    /// <param name="after">The compared document.</param>
    /// <param name="page">The compared page.</param>
    /// <returns>The difference, or <see langword="null"/> when the page is effectively unchanged.</returns>
    private static DocumentPageDifference? ToPageDifference(HyperPdfDocument before, HyperPdfDocument after, PdfPageComparison page)
    {
        switch (page.Kind)
        {
            case PdfPageChangeKind.Unchanged:
            {
                return null;
            }

            case PdfPageChangeKind.Inserted:
            {
                var added = page.AfterIndex >= 0 ? CountPageWords(after, page.AfterIndex) : 0;
                return new(Math.Max(0, page.AfterIndex), -1, page.AfterIndex, DocumentPageChangeKind.Inserted, added, 0);
            }

            case PdfPageChangeKind.Deleted:
            {
                var removed = page.BeforeIndex >= 0 ? CountPageWords(before, page.BeforeIndex) : 0;
                return new(Math.Max(0, page.BeforeIndex), page.BeforeIndex, -1, DocumentPageChangeKind.Deleted, 0, removed);
            }

            case PdfPageChangeKind.Moved:
            {
                var words = CountTextChanges(page.TextChanges);
                var look = PixelShare(before.Document, page.BeforeIndex, after.Document, page.AfterIndex, page.ChangedPixels);
                return new(page.BeforeIndex, page.BeforeIndex, page.AfterIndex, DocumentPageChangeKind.Moved, words.Added, words.Removed)
                {
                    LookChange = look,
                    RotationChanged = page.RotationChanged,
                    ChangedRegions = ToRects(page.PixelRegions),
                };
            }

            default:
            {
                var words = CountTextChanges(page.TextChanges);
                var look = PixelShare(before.Document, page.BeforeIndex, after.Document, page.AfterIndex, page.ChangedPixels);
                return words.Added + words.Removed == 0 && !page.RotationChanged && look < MinimumLookChange
                    ? null
                    : new(page.BeforeIndex, page.BeforeIndex, page.AfterIndex, DocumentPageChangeKind.Changed, words.Added, words.Removed)
                    {
                        LookChange = look,
                        RotationChanged = page.RotationChanged,
                        ChangedRegions = ToRects(page.PixelRegions),
                    };
            }
        }
    }

    /// <summary>Counts added and removed words across a page's word diff runs.</summary>
    /// <param name="changes">The word diff runs.</param>
    /// <returns>The added and removed word counts.</returns>
    private static WordDelta CountTextChanges(IReadOnlyList<PdfTextChange> changes)
    {
        var added = 0;
        var removed = 0;
        foreach (var change in changes)
        {
            added += CountWords(change.AfterText);
            removed += CountWords(change.BeforeText);
        }

        return new(added, removed);
    }

    /// <summary>Counts words on one page of a document.</summary>
    /// <param name="document">The document.</param>
    /// <param name="pageIndex">The zero based page index.</param>
    /// <returns>The word count.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int CountPageWords(HyperPdfDocument document, int pageIndex) =>
        CountWords(document.GetText(pageIndex, 0, document.GetCharacterCount(pageIndex)));

    /// <summary>Counts whitespace-delimited words in a string without allocating an array.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The word count.</returns>
    private static int CountWords(ReadOnlySpan<char> text)
    {
        var words = 0;
        var inWord = false;
        foreach (var ch in text)
        {
            if (char.IsWhiteSpace(ch))
            {
                inWord = false;
            }
            else if (!inWord)
            {
                inWord = true;
                words++;
            }
        }

        return words;
    }

    /// <summary>Computes the share of rendered pixels that changed on a paired page.</summary>
    /// <param name="before">The first document.</param>
    /// <param name="beforePage">The first page index.</param>
    /// <param name="after">The second document.</param>
    /// <param name="afterPage">The second page index.</param>
    /// <param name="changedPixels">The count of changed pixels.</param>
    /// <returns>The share of changed pixels, from 0 to 1.</returns>
    private static double PixelShare(PdfDocument before, int beforePage, PdfDocument after, int afterPage, int changedPixels)
    {
        if (changedPixels <= 0 || beforePage < 0 || afterPage < 0)
        {
            return 0;
        }

        PdfPageRenderer.GetPixelSize(PdfDocumentPages.GetPage(before, beforePage), 0, HyperPdfDocumentComparerService.CompareScale, out var bw, out var bh);
        PdfPageRenderer.GetPixelSize(PdfDocumentPages.GetPage(after, afterPage), 0, HyperPdfDocumentComparerService.CompareScale, out var aw, out var ah);
        var total = Math.Max(1, Math.Max(bw * bh, aw * ah));
        return Math.Clamp((double)changedPixels / total, 0, 1);
    }

    /// <summary>Converts library viewer rectangles to core page rectangles.</summary>
    /// <param name="regions">The library viewer rectangles.</param>
    /// <returns>The core page rectangles.</returns>
    private static PageRect[] ToRects(IReadOnlyList<PdfViewerRect> regions)
    {
        if (regions.Count == 0)
        {
            return [];
        }

        var result = new PageRect[regions.Count];
        for (var i = 0; i < result.Length; i++)
        {
            var region = regions[i];
            result[i] = PageRect.FromEdges(region.Left, region.Top, region.Right, region.Bottom);
        }

        return result;
    }
}
