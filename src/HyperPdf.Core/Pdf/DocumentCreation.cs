// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Creation;
using HyperPdfLibrary.Creation;
using HyperPdfLibrary.Document;

namespace HyperPdf.Engine;

/// <summary>Makes a new document and writes it.</summary>
internal static class DocumentCreation
{
    /// <summary>Runs Create against the library.</summary>
    /// <param name="request">The request.</param>
    /// <param name="destination">The destination.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The library's task.</returns>
    internal static async ValueTask<DocumentCreationResult> CreateAsync(DocumentCreationRequest request, Stream destination, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(destination);
        var creator = new PdfDocumentCreator(DocumentCreationMapping.ToOptions(request));
        var sources = new Dictionary<string, PdfDocument>(StringComparer.Ordinal);
        try
        {
            var font = DocumentCreationMapping.AddFont(creator, request);
            var options = new PdfFlowOptions(font)
            {
                PageWidth = request.PageWidth,
                PageHeight = request.PageHeight,
                Margin = request.Margin,
                BodySize = request.BodySize,
                PageNumbers = request.PageNumbers,
            };
            await DocumentBlocks.AddBlocksAsync(creator, request.Blocks, options, sources, cancellationToken).ConfigureAwait(false);
            var report = await creator.SaveAsync(destination, cancellationToken).ConfigureAwait(false);
            return new(report.PageCount, report.IsTagged, report.ClaimsPdfUa, report.Notes);
        }
        finally
        {
            foreach (var source in sources.Values)
            {
                source.Dispose();
            }
        }
    }
}
