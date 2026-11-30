// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Core.Documents;

/// <summary>Extracts raster pictures embedded in the document.</summary>
public interface IEmbeddedImageExporter : IDocumentFeature
{
    /// <summary>Writes each distinct picture that meets the size filter.</summary>
    /// <param name="minimumPixels">The minimum width and height in pixels.</param>
    /// <param name="write">Receives each suggested name, the image bytes and the cancellation token.</param>
    /// <param name="cancellationToken">Cancels extraction and writing.</param>
    /// <returns>The number of pictures written.</returns>
    Task<int> ExportAsync(int minimumPixels, Func<string, ReadOnlyMemory<byte>, CancellationToken, Task> write, CancellationToken cancellationToken);
}
