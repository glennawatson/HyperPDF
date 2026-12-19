// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using HyperPdf.Core.Documents;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.Structure.Tagged;

namespace HyperPdf.Engine;

/// <summary>Reads the start of the text each tag holds on a page.</summary>
internal static class HyperPdfTagTexts
{
    /// <summary>The longest start of a tag's text that is kept.</summary>
    private const int KeptLength = 80;

    /// <summary>The line breaks a tag's text can have, which a row of a list cannot show.</summary>
    private static readonly SearchValues<char> Breaks = SearchValues.Create("\r\n\t");

    /// <summary>Reads the tags' texts on some pages, after preparing each page.</summary>
    /// <param name="owner">The document owning the pages.</param>
    /// <param name="pages">The zero-based pages; any the document does not have are left out.</param>
    /// <param name="token">Cancels preparing and reading the pages.</param>
    /// <returns>The texts; a tag that goes on over several pages has one for each.</returns>
    internal static async Task<DocumentTagText[]> ReadAsync(HyperPdfDocument owner, int[] pages, CancellationToken token)
    {
        var result = new List<DocumentTagText>();
        foreach (var page in pages)
        {
            token.ThrowIfCancellationRequested();
            ObjectDisposedException.ThrowIf(owner.IsDisposed, owner);
            if ((uint)page >= (uint)owner.PageCount)
            {
                continue;
            }

            await PdfDocumentPages.PrefetchPageAsync(owner.Document, page, token).ConfigureAwait(false);
            ObjectDisposedException.ThrowIf(owner.IsDisposed, owner);
            Collect(PdfReadingStructure.ReadTagged(owner.Document, page, token).Nodes, result, token);
        }

        return [.. result];
    }

    /// <summary>Puts the start of a text on one line.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The start, with an ellipsis when it was cut.</returns>
    internal static string StartOf(string text)
    {
        var start = text.AsSpan().Trim();
        var cut = start.Length > KeptLength;
        start = cut ? start[..KeptLength].TrimEnd() : start;
        if (!cut && start.Length == text.Length && !start.ContainsAny(Breaks))
        {
            return text;
        }

        return string.Create(start.Length + (cut ? 1 : 0), start, static (line, source) =>
        {
            line[^1] = '…';
            source.CopyTo(line);
            line.ReplaceAny(Breaks, ' ');
        });
    }

    /// <summary>Walks the nodes of a page and takes the text of each that a tag made.</summary>
    /// <param name="nodes">The sibling nodes.</param>
    /// <param name="result">Receives the texts.</param>
    /// <param name="token">Cancels the walk between nodes.</param>
    private static void Collect(IReadOnlyList<PdfSemanticNode> nodes, List<DocumentTagText> result, CancellationToken token)
    {
        for (var i = 0; i < nodes.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            var node = nodes[i];
            if (node.Element is { Id.Number: > 0 } element && node.Text is { Length: > 0 } text)
            {
                result.Add(new(element.Id.Number, StartOf(text)));
            }

            Collect(node.Children, result, token);
        }
    }
}
