// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using HyperPdfLibrary.Content;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.Graphics.Colors;

namespace HyperPdf.Engine;

/// <summary>Finds the page's ink names and opens a preview for that page.</summary>
/// <param name="owner">The open PDF.</param>
[DebuggerDisplay("HyperPdfPageInkPreview")]
internal sealed class HyperPdfPageInkPreview(HyperPdfDocument owner) : IPageInkPreview
{
    /// <inheritdoc/>
    public IDocument Document => owner;

    /// <inheritdoc/>
    public async Task<string[]> ReadInksAsync(int page, CancellationToken cancellationToken)
    {
        var painted = await PdfDocumentColorants.GetPageColorantsAsync(owner.Document, page, cancellationToken).ConfigureAwait(false);
        List<string> inks = [ContentColorants.Cyan, ContentColorants.Magenta, ContentColorants.Yellow, ContentColorants.Black];
        foreach (var ink in painted)
        {
            if (ink.Kind == PdfColorantKind.Spot && ink.Name != ContentColorants.All)
            {
                inks.Add(ink.Name);
            }
        }

        return [.. inks];
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IPageInkPreviewSession Open(int page, string[] inks) => new HyperPdfPageInkPreviewSession(owner.Document, page, owner.GetPageSize(page), inks);
}
