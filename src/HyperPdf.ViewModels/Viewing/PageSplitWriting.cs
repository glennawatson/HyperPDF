// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using HyperPdf.Core.Documents;
using HyperPdf.ViewModels.Output;
using HyperPdf.ViewModels.Sidebar;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Writes the parts of a document that is split into files.</summary>
internal static class PageSplitWriting
{
    /// <summary>The number of bytes in a mebibyte.</summary>
    private const long BytesPerMebibyte = 1_048_576;

    /// <summary>The growth factor used when finding a range that fits the size limit.</summary>
    private const int SearchGrowth = 2;

    /// <summary>Writes the PDF parts in order without overwriting files already in the output folder.</summary>
    /// <param name="manager">The page exporter.</param>
    /// <param name="folder">The output folder.</param>
    /// <param name="name">The base file name.</param>
    /// <param name="pageCount">The number of pages to split.</param>
    /// <param name="rule">The limit and whether it is a size in mebibytes.</param>
    /// <param name="reportProgressAsync">Shows the first page of each part before that part is written.</param>
    /// <param name="cancellationToken">Stops the export.</param>
    /// <returns>The completed and oversized file counts.</returns>
    internal static async Task<PageSplitResult> WriteSplitAsync(
        IPageManager manager,
        string folder,
        string name,
        int pageCount,
        PageSplitRule rule,
        Func<int, CancellationToken, Task>? reportProgressAsync,
        CancellationToken cancellationToken)
    {
        var written = 0;
        var oversized = 0;
        var start = 0;
        while (start < pageCount)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (reportProgressAsync is not null)
            {
                await reportProgressAsync(start + 1, cancellationToken).ConfigureAwait(false);
            }

            using var copy = new TemporaryCopy(Path.Combine(folder, $".{Guid.NewGuid():N}.tmp"));
            var count = rule.BySize
                ? await FitPartAsync(manager, copy.Stream, start, pageCount - start, rule.Limit * BytesPerMebibyte, cancellationToken).ConfigureAwait(false)
                : await WritePartAsync(manager, copy.Stream, start, Math.Min(rule.Limit, pageCount - start), cancellationToken).ConfigureAwait(false);
            if (count == 0)
            {
                count = 1;
                oversized++;
            }

            copy.MoveToAvailableName(Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"{name}-part-{written + 1}.pdf")), cancellationToken);
            start += count;
            written++;
        }

        return new(written, oversized);
    }

    /// <summary>Creates an array containing a contiguous range of page indexes.</summary>
    /// <param name="start">The first page index.</param>
    /// <param name="count">The number of indexes.</param>
    /// <returns>The page indexes.</returns>
    internal static int[] CopyRange(int start, int count)
    {
        var pages = new int[count];
        for (var index = 0; index < count; index++)
        {
            pages[index] = start + index;
        }

        return pages;
    }

    /// <summary>Finds where each part starts: the pages the top bookmarks point at, lowest first, with the first part always starting at the first page.</summary>
    /// <param name="bookmarks">The top bookmarks.</param>
    /// <param name="pageCount">The document's pages.</param>
    /// <returns>The first page of each part.</returns>
    internal static List<int> PartStarts(OutlineItemViewModel[] bookmarks, int pageCount)
    {
        var starts = new SortedSet<int> { 0 };
        foreach (var bookmark in bookmarks)
        {
            if (bookmark.Target is { Kind: LinkTargetKind.Page, PageIndex: >= 0 } target && target.PageIndex < pageCount)
            {
                _ = starts.Add(target.PageIndex);
            }
        }

        return [.. starts];
    }

    /// <summary>Finds and writes a contiguous set of pages whose finished PDF meets the size limit.</summary>
    /// <param name="manager">The page exporter.</param>
    /// <param name="stream">The reusable temporary file.</param>
    /// <param name="start">The first page index.</param>
    /// <param name="remaining">The remaining number of pages.</param>
    /// <param name="maximumBytes">The largest allowed file.</param>
    /// <param name="cancellationToken">Stops the export.</param>
    /// <returns>The number of pages, or zero if the first page alone exceeds the limit.</returns>
    private static async Task<int> FitPartAsync(IPageManager manager, Stream stream, int start, int remaining, long maximumBytes, CancellationToken cancellationToken)
    {
        var fitting = 0;
        var ceiling = remaining;
        var count = 1;
        while (true)
        {
            _ = await WritePartAsync(manager, stream, start, count, cancellationToken).ConfigureAwait(false);
            if (stream.Length <= maximumBytes)
            {
                fitting = count;
                if (count == ceiling)
                {
                    return count;
                }
            }
            else if (count == 1)
            {
                return 0;
            }
            else
            {
                ceiling = count - 1;
            }

            if (fitting == ceiling)
            {
                break;
            }

            // Grow quickly until a part is too large, then narrow the known range.
            count = ceiling == remaining
                ? (int)Math.Min((long)count * SearchGrowth, ceiling)
                : ceiling - ((ceiling - fitting - 1) / SearchGrowth);
        }

        _ = await WritePartAsync(manager, stream, start, fitting, cancellationToken).ConfigureAwait(false);
        if (stream.Length <= maximumBytes)
        {
            return fitting;
        }

        // A rewritten copy can differ in size. Keep the output and page count in sync.
        _ = await WritePartAsync(manager, stream, start, 1, cancellationToken).ConfigureAwait(false);
        return stream.Length <= maximumBytes ? 1 : 0;
    }

    /// <summary>Replaces the temporary PDF with copies of the specified pages.</summary>
    /// <param name="manager">The page exporter.</param>
    /// <param name="stream">The temporary PDF.</param>
    /// <param name="start">The first page index.</param>
    /// <param name="count">The number of pages.</param>
    /// <param name="cancellationToken">Stops the export.</param>
    /// <returns>The number of pages written.</returns>
    private static async Task<int> WritePartAsync(IPageManager manager, Stream stream, int start, int count, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        stream.SetLength(0);
        stream.Position = 0;
        _ = await manager.Extract(CopyRange(start, count), stream).ToTask(cancellationToken).ConfigureAwait(false);
        return count;
    }
}
