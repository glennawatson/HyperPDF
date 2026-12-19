// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.ViewModels.Tests;

/// <summary>A file a test gives as a picture, deleted when the test ends.</summary>
internal sealed class PictureFile : IDisposable
{
    /// <summary>Initializes a new instance of the <see cref="PictureFile"/> class.</summary>
    /// <param name="bytes">What the file holds.</param>
    internal PictureFile(byte[] bytes)
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"hyperpdf-picture-{Guid.NewGuid():N}.png");
        File.WriteAllBytes(Path, bytes);
    }

    /// <summary>Gets where the file is.</summary>
    internal string Path { get; }

    /// <inheritdoc/>
    public void Dispose() => File.Delete(Path);
}
