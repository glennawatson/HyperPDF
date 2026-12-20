// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;
using HyperPdf.Core.Documents;
using HyperPdf.ViewModels.Output;
using HyperPdf.ViewModels.Rendering;
using HyperPdfLibrary;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Copies, shuffles and reads pages, and words what was done to them.</summary>
internal static class PageEdits
{
    /// <summary>The pages of a pair when pages are shuffled in: one of the document's and one of the file's.</summary>
    private const int PairSize = 2;

    /// <summary>Compares two page-index selections without an iterator allocation.</summary>
    /// <param name="current">The current selection.</param>
    /// <param name="next">The proposed selection.</param>
    /// <returns>True when each index matches.</returns>
    internal static bool SameIndexes(ReadOnlySpan<int> current, int[] next)
    {
        if (current.Length != next.Length)
        {
            return false;
        }

        for (var index = 0; index < next.Length; index++)
        {
            if (current[index] != next[index])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Says what a page edit or copy could not keep: separation pages and trap networks.</summary>
    /// <param name="report">The report.</param>
    /// <returns>The notice, or <see langword="null"/> when everything was kept.</returns>
    internal static string? CopyNotice(PageEditReport report)
    {
        var separations = SeparationText.ChangeNotice(CollectionsMarshal.AsSpan(report.SeparationChanges));
        if (report.TrapNetworkWarnings.Count == 0)
        {
            return separations;
        }

        var traps = SaveText.TrapNetworkNotice(CollectionsMarshal.AsSpan(report.TrapNetworkWarnings));
        return separations is null ? traps : $"{separations} {traps}";
    }

    /// <summary>Copies page indexes from memory without an iterator allocation.</summary>
    /// <param name="pages">The page indexes.</param>
    /// <returns>A copy of the page indexes.</returns>
    internal static int[] CopyPages(ReadOnlyMemory<int> pages)
    {
        var copy = new int[pages.Length];
        pages.Span.CopyTo(copy);
        return copy;
    }

    /// <summary>Gets a history command label.</summary>
    /// <param name="label">The edit label.</param>
    /// <param name="command">The command name, used alone when there is no edit.</param>
    /// <param name="withLabel">The command name with the edit's place in it, so each language orders the words itself.</param>
    /// <returns>The command label.</returns>
    internal static string GetHistoryText(string? label, string command, string withLabel) =>
        label is null ? command : UiText.Format(withLabel, UiText.Get(label));

    /// <summary>Checks whether an operation failure can be shown as a user notice.</summary>
    /// <param name="exception">The operation failure.</param>
    /// <returns>True for expected file, parser or stale-document failures.</returns>
    internal static bool IsExpectedFailure(Exception exception) => exception is
        PdfException or InvalidDataException or IOException or UnauthorizedAccessException or
        NotSupportedException or InvalidOperationException or ArgumentOutOfRangeException;

    /// <summary>Reads each picture file in order, skipping the ones that cannot be read.</summary>
    /// <param name="head">The render head that decodes pictures.</param>
    /// <param name="paths">The picture file paths.</param>
    /// <param name="cancellationToken">Stops reading between files.</param>
    /// <returns>The pictures that were read.</returns>
    internal static PageImageSource[] ReadImages(IRenderHead head, string[] paths, CancellationToken cancellationToken)
    {
        var images = new List<PageImageSource>(paths.Length);
        foreach (var path in paths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (head.LoadImage(path) is { } decoded)
            {
                images.Add(new(decoded.Pixels, decoded.Width, decoded.Height));
            }
        }

        return [.. images];
    }

    /// <summary>Lists where the pages shuffled in from a file end up.</summary>
    /// <param name="own">The document's pages before.</param>
    /// <param name="added">The pages shuffled in.</param>
    /// <returns>Their indexes, lowest first.</returns>
    internal static List<int> ShuffledIn(int own, int added)
    {
        var pages = new List<int>(added);
        var pairs = Math.Min(own, added);
        for (var index = 0; index < pairs; index++)
        {
            pages.Add((index * PairSize) + 1);
        }

        // The file's pages left over when the document runs out follow every other page.
        for (var index = pairs; index < added; index++)
        {
            pages.Add(own + index);
        }

        return pages;
    }
}
