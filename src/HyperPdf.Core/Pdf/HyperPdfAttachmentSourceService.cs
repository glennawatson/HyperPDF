// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Attachments;
using HyperPdf.Core.Documents;

namespace HyperPdf.Engine;

/// <summary>Provides IAttachmentSource through the owning document.</summary>
internal sealed class HyperPdfAttachmentSourceService : IAttachmentSource
{
    /// <summary>The document owning this feature's resources.</summary>
    private readonly HyperPdfDocument _owner;

    /// <summary>Initializes a new instance of the <see cref="HyperPdfAttachmentSourceService"/> class.</summary>
    /// <param name="owner">The owning document.</param>
    internal HyperPdfAttachmentSourceService(HyperPdfDocument owner) => _owner = owner;

    /// <inheritdoc/>
    public IDocument Document => _owner;

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public DocumentAttachment[] GetAttachments() => HyperPdfDocumentAttachments.GetAttachments(_owner);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public PortfolioSummary? GetPortfolioSummary() => HyperPdfDocumentAttachments.GetPortfolioSummary(_owner);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool SaveAttachment(int index, Stream destination) => HyperPdfDocumentAttachments.SaveAttachment(
            _owner,
            index,
            destination);
}
