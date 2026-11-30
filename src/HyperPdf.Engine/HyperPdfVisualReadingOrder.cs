// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.Structure.Tagged;

namespace HyperPdf.Engine;

/// <summary>Finds the locations of a page's editable reading-order regions.</summary>
internal static class HyperPdfVisualReadingOrder
{
    /// <summary>Reads the tagged regions in reading order after preparing the page.</summary>
    /// <param name="owner">The document owning the page.</param>
    /// <param name="page">The zero-based page.</param>
    /// <param name="token">Cancels preparing and reading the page.</param>
    /// <returns>The regions in logical order.</returns>
    internal static async Task<TagReadingRegion[]> ReadAsync(HyperPdfDocument owner, int page, CancellationToken token)
    {
        ObjectDisposedException.ThrowIf(owner.IsDisposed, owner);
        if ((uint)page >= (uint)owner.PageCount)
        {
            return [];
        }

        await PdfDocumentPages.PrefetchPageAsync(owner.Document, page, token).ConfigureAwait(false);
        return Read(owner, page, token);
    }

    /// <summary>Takes a consistent snapshot of the regions.</summary>
    /// <param name="owner">The document owning the page.</param>
    /// <param name="page">The zero-based page.</param>
    /// <param name="token">Cancels the walk.</param>
    /// <returns>The tagged regions.</returns>
    private static TagReadingRegion[] Read(HyperPdfDocument owner, int page, CancellationToken token)
    {
        using var access = HyperPdfNavigation.EnterPageRead(owner);
        ObjectDisposedException.ThrowIf(owner.IsDisposed, owner);
        if ((uint)page >= (uint)owner.PageCount)
        {
            return [];
        }

        var result = new List<TagReadingRegion>();
        Collect(PdfReadingStructure.ReadTagged(owner.Document, page, token).Nodes, result, token);
        return [.. result];
    }

    /// <summary>Walks the visible blocks in their tagged order.</summary>
    /// <param name="nodes">The sibling nodes to read.</param>
    /// <param name="result">Receives the editable regions.</param>
    /// <param name="token">Cancels the walk between regions.</param>
    private static void Collect(IReadOnlyList<PdfSemanticNode> nodes, List<TagReadingRegion> result, CancellationToken token)
    {
        for (var i = 0; i < nodes.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            var node = nodes[i];
            if (node.Element is { Id.IsValid: true } element && !node.Bounds.IsEmpty && !TaggedBlockWalker.IsGroup(node))
            {
                var box = node.Bounds;
                result.Add(new(element.Id.Number, new(box.Left, box.Top, box.Width, box.Height)));
            }
            else
            {
                Collect(node.Children, result, token);
            }
        }
    }
}
