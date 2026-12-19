// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdfLibrary.Comparison;
using HyperPdfLibrary.Rendering;

namespace HyperPdf.Engine;

/// <summary>Compares two engine documents using page alignment, word diffs, pixel diffs and metadata comparison.</summary>
/// <param name="owner">The owning document.</param>
internal sealed class HyperPdfDocumentComparerService(HyperPdfDocument owner) : IDocumentComparer
{
    /// <summary>The pixels per point used for visual comparison.</summary>
    internal const float CompareScale = 0.5F;

    /// <summary>The channel difference out of 255 treated as antialiasing rather than a visual change.</summary>
    private const int CompareChannelTolerance = 40;

    /// <inheritdoc/>
    public IDocument Document => owner;

    /// <inheritdoc/>
    public async Task<DocumentComparisonReport?> CompareAsync(IDocument other, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (other is not HyperPdfDocument otherPdf)
        {
            return null;
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (owner.IsDisposed || otherPdf.IsDisposed)
        {
            return new([], []);
        }

        // The page lock is thread bound and cannot be held across the await, so the comparison relies on the library's documents
        // being safe to read while the viewer edits them. A document closed during the comparison ends it with an empty report.
        try
        {
            using var beforeRenderer = new PdfPageRenderer(owner.Document);
            using var afterRenderer = new PdfPageRenderer(otherPdf.Document);
            var options = new PdfCompareOptions { BeforeRenderer = beforeRenderer, AfterRenderer = afterRenderer, Scale = CompareScale, ChannelTolerance = CompareChannelTolerance };
            var result = await PdfDocumentComparison.CompareAsync(owner.Document, otherPdf.Document, options, cancellationToken).ConfigureAwait(false);
            return DocumentComparisons.ToReport(owner, otherPdf, result);
        }
        catch (ObjectDisposedException)
        {
            return new([], []);
        }
    }
}
