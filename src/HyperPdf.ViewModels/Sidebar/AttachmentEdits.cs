// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdfLibrary.Document;

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>Attaches files to an open document and takes them out straight through the library, naming each by its place in the list.</summary>
internal static class AttachmentEdits
{
    /// <summary>Attaches a file.</summary>
    /// <param name="library">The library document.</param>
    /// <param name="name">The file name to show.</param>
    /// <param name="data">The file's bytes.</param>
    /// <param name="cancellationToken">Cancels the edit.</param>
    /// <returns>A task that ends once the file is attached.</returns>
    internal static async ValueTask AddAsync(PdfDocument library, string name, ReadOnlyMemory<byte> data, CancellationToken cancellationToken) =>
        _ = await PdfDocumentAttachmentEditing.AddAttachmentAsync(library, new(name, data), cancellationToken).ConfigureAwait(false);

    /// <summary>Takes an attached file out of the document.</summary>
    /// <param name="library">The library document.</param>
    /// <param name="index">The file's place in the list the view shows.</param>
    /// <param name="cancellationToken">Cancels the edit.</param>
    /// <returns>A task that ends once the file is removed.</returns>
    /// <exception cref="ArgumentException">The document has no file at that place any more.</exception>
    internal static async ValueTask RemoveAsync(PdfDocument library, int index, CancellationToken cancellationToken)
    {
        var attachments = PdfDocumentAttachments.GetAttachments(library);
        if ((uint)index >= (uint)attachments.Count)
        {
            throw new ArgumentException("That file is no longer attached to the document.", nameof(index));
        }

        _ = await PdfDocumentAttachmentEditing.RemoveAttachmentAsync(library, attachments[index].Key, cancellationToken).ConfigureAwait(false);
    }
}
