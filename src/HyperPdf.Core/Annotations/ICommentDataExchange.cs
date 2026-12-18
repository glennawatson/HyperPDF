// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdf.Core.Forms;

namespace HyperPdf.Core.Annotations;

/// <summary>Exchanges editable comments and replies with a local data file.</summary>
public interface ICommentDataExchange : IDocumentFeature
{
    /// <summary>Writes the document's comments as FDF.</summary>
    /// <param name="cancellationToken">Cancels the export.</param>
    /// <returns>The FDF bytes.</returns>
    byte[] Export(CancellationToken cancellationToken);

    /// <summary>Writes the document's comments as FDF or XFDF.</summary>
    /// <param name="format">The interchange file format.</param>
    /// <param name="cancellationToken">Cancels the export.</param>
    /// <returns>The FDF or XFDF bytes.</returns>
    byte[] Export(FormDataFormat format, CancellationToken cancellationToken);

    /// <summary>Imports comments and replies as one undoable edit.</summary>
    /// <param name="data">The FDF or XFDF bytes.</param>
    /// <param name="cancellationToken">Cancels the import.</param>
    /// <returns>The number of comments imported and skipped, or a reason the file was refused.</returns>
    CommentDataImportResult Import(byte[] data, CancellationToken cancellationToken);
}
