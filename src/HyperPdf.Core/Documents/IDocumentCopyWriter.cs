// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Core.Documents;

/// <summary>Writes the current PDF and its edits to a copy.</summary>
public interface IDocumentCopyWriter : IDocumentFeature
{
    /// <summary>Writes a copy into the supplied stream.</summary>
    /// <param name="destination">The destination stream.</param>
    /// <param name="token">Cancels the write.</param>
    /// <returns>Whether the copy was written.</returns>
    ValueTask<bool> WriteCopyAsync(Stream destination, CancellationToken token);
}
