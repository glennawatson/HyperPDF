// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Desktop.Views;

namespace HyperPdf.Desktop.Tests;

/// <summary>Checks that page pictures reach image views with their size and pixels unchanged.</summary>
public sealed class PagePicturesTests
{
    /// <summary>The picture's width.</summary>
    private const int Width = 3;

    /// <summary>The picture's height.</summary>
    private const int Height = 2;

    /// <summary>The bytes per pixel.</summary>
    private const int Bytes = 4;

    /// <summary>Verifies that the picture keeps its size and shares its pixels.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ToImage_KeepsThePixels()
    {
        var pixels = new byte[Width * Height * Bytes];
        pixels[1] = byte.MaxValue;

        var image = PagePictures.ToImage(new(pixels, Width, Height));

        await Assert.That(image.Width).IsEqualTo(Width);
        await Assert.That(image.Height).IsEqualTo(Height);
        await Assert.That(image.IsComplete).IsTrue();
        await Assert.That(image.Bgra.Span[1]).IsEqualTo(byte.MaxValue);
    }
}
