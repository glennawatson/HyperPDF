// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Core.Documents;

/// <summary>Lists the sound, video and 3D models a document carries and writes them out. Nothing plays automatically.</summary>
public interface IDocumentMediaSource : IDocumentFeature
{
    /// <summary>Gets the media of the document, in page order.</summary>
    /// <returns>The media; empty when the document has none.</returns>
    DocumentMedia[] GetMedia();

    /// <summary>Writes a piece of media into a stream, as a file an external viewer or player can open.</summary>
    /// <param name="index">The <see cref="DocumentMedia.Index"/>.</param>
    /// <param name="destination">The stream receiving the file.</param>
    /// <returns><see langword="true"/> when the whole file was written.</returns>
    bool SaveMedia(int index, Stream destination);

    /// <summary>Renders a still preview frame and summary for a <see cref="DocumentMediaKind.ThreeD"/> item.</summary>
    /// <param name="index">The <see cref="DocumentMedia.Index"/>.</param>
    /// <param name="width">The requested preview width in pixels.</param>
    /// <param name="height">The requested preview height in pixels.</param>
    /// <param name="cancellationToken">Cancels decoding and rendering.</param>
    /// <returns>The preview, or <see langword="null"/> when the item is not a 3D model.</returns>
    DocumentModelPreview? RenderModelPreview(int index, int width, int height, CancellationToken cancellationToken);
}
