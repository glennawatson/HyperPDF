// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>Writes a document's media to files.</summary>
internal static class MediaFiles
{
    /// <summary>Writes media into a new file.</summary>
    /// <param name="source">The document's media.</param>
    /// <param name="index">The media's index.</param>
    /// <param name="path">Where to write it.</param>
    /// <returns><see langword="true"/> when written.</returns>
    internal static bool WriteFile(IDocumentMediaSource source, int index, string path)
    {
        using var stream = File.Create(path);
        return source.SaveMedia(index, stream);
    }
}
