// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Forms;
using HyperPdfLibrary;
using HyperPdfLibrary.Editing;
using HyperPdfLibrary.Interchange;

namespace HyperPdf.Engine;

/// <summary>Uses the PDF interchange reader and writer for editable comments.</summary>
/// <param name="owner">The document exchanging comments.</param>
[DebuggerDisplay("HyperPdfCommentDataExchange: {Document.FilePath}")]
internal sealed class HyperPdfCommentDataExchange(HyperPdfDocument owner) : ICommentDataExchange
{
    /// <summary>The edit's label in the undo history.</summary>
    private const string UndoLabel = "Import comments";

    /// <inheritdoc/>
    public IDocument Document => owner;

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public byte[] Export(CancellationToken cancellationToken) => Export(FormDataFormat.Fdf, cancellationToken);

    /// <inheritdoc/>
    public byte[] Export(FormDataFormat format, CancellationToken cancellationToken)
    {
        PdfInterchangeData data;
        lock (owner.EditGate)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ObjectDisposedException.ThrowIf(owner.IsDisposed, owner);
            data = ReadComments();
            data.FileHref = Path.GetFileName(owner.FilePath);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return format == FormDataFormat.Xfdf ? XfdfWriter.Write(data) : FdfWriter.Write(data);
    }

    /// <inheritdoc/>
    public CommentDataImportResult Import(byte[] data, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(data);
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var incoming = data.AsSpan().StartsWith("%FDF"u8) ? FdfReader.Read(data) : XfdfReader.Read(data);
            incoming.Fields.Clear();
            lock (owner.EditGate)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return ImportComments(incoming, cancellationToken);
            }
        }
        catch (PdfException)
        {
            return new(0, 0, "Could not read the comment data file.");
        }
    }

    /// <summary>Reads the current comments, omitting annotations deleted from the open document.</summary>
    /// <returns>The comment data.</returns>
    private PdfInterchangeData ReadComments()
    {
        if (owner.AnnotationState is not { } annotations)
        {
            return PdfInterchange.Export(owner.Document, PdfInterchangeContent.Annotations);
        }

        lock (annotations.Gate)
        {
            var hidden = HyperPdfAnnotationSaving.HideRemoved(annotations);
            try
            {
                return PdfInterchange.Export(owner.Document, PdfInterchangeContent.Annotations);
            }
            finally
            {
                HyperPdfAnnotationSaving.Restore(annotations, hidden);
            }
        }
    }

    /// <summary>Applies matching comment data within the document's undo transaction.</summary>
    /// <param name="incoming">The parsed comments.</param>
    /// <param name="cancellationToken">Rolls the edit back on cancellation.</param>
    /// <returns>The outcome of the import.</returns>
    private CommentDataImportResult ImportComments(PdfInterchangeData incoming, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(owner.IsDisposed, owner);
        var destination = PdfInterchange.Export(owner.Document, PdfInterchangeContent.None);
        if (!string.IsNullOrEmpty(incoming.OriginalId) && !string.IsNullOrEmpty(destination.OriginalId)
            && !string.Equals(incoming.OriginalId, destination.OriginalId, StringComparison.OrdinalIgnoreCase))
        {
            return new(0, 0, "This comment data belongs to a different PDF.");
        }

        if (!HyperPdfEditTransactions.TryBegin(owner.Document, UndoLabel, PdfCacheScopes.None, out var transaction))
        {
            return new(0, 0, "Finish the current edit before importing comments.");
        }

        using var scope = transaction;
        var result = PdfInterchange.Import(owner.Document, incoming);
        cancellationToken.ThrowIfCancellationRequested();
        var applied = result.AnnotationsAdded + result.AnnotationsReplaced;
        if (applied > 0)
        {
            transaction.Commit();
            if (owner.AnnotationState is { } annotations)
            {
                HyperPdfAnnotationReading.InvalidatePages(annotations);
            }
        }

        return new(applied, result.AnnotationsSkipped, null);
    }
}
