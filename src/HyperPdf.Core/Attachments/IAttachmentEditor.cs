// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;

namespace HyperPdf.Core.Attachments;

/// <summary>
/// Adds and removes embedded files. A file is named by the <see cref="DocumentAttachment.Index"/> that
/// <see cref="IAttachmentSource.GetAttachments"/> reports. Each edit is one step in the document's undo history, and a refusal
/// comes back as a result with the reason, for example when the document's PDF/A level does not allow attached files.
/// </summary>
public interface IAttachmentEditor : IDocumentFeature
{
    /// <summary>Attaches a file.</summary>
    /// <param name="name">The file name.</param>
    /// <param name="data">The file's bytes.</param>
    /// <returns>A cold signal giving the outcome once; unsubscribing cancels the work.</returns>
    IObservable<DocumentEditResult> AddAttachment(string name, ReadOnlyMemory<byte> data);

    /// <summary>Removes an attached file.</summary>
    /// <param name="index">The file's <see cref="DocumentAttachment.Index"/>.</param>
    /// <returns>A cold signal giving the outcome once; unsubscribing cancels the work.</returns>
    IObservable<DocumentEditResult> RemoveAttachment(int index);
}
