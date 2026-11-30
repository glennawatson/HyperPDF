// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;

namespace HyperPdf.Core.Attachments;

/// <summary>Reads the files embedded in a document. Safe to call from any thread.</summary>
public interface IAttachmentSource : IDocumentFeature
{
    /// <summary>Gets the embedded files, read once.</summary>
    /// <returns>The attachments.</returns>
    DocumentAttachment[] GetAttachments();

    /// <summary>Gets how the document's portfolio asks for its files to be shown.</summary>
    /// <returns>The summary, or <see langword="null"/> when the document is not a portfolio.</returns>
    PortfolioSummary? GetPortfolioSummary() => null;

    /// <summary>Copies an embedded file's contents into a stream.</summary>
    /// <param name="index">The attachment index.</param>
    /// <param name="destination">The stream receiving the contents.</param>
    /// <returns><see langword="true"/> when the whole file was written.</returns>
    bool SaveAttachment(int index, Stream destination);
}
