// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Documents;
using HyperPresentation.Core.Rendering;

namespace HyperPdf.Viewer.Chrome.Forms;

/// <summary>Shows a local preview image until the review dialog closes.</summary>
/// <param name="surfaces">The window's surface factory.</param>
[DebuggerDisplay("ReviewImageSurface: {_shown.Width} × {_shown.Height}")]
internal sealed class ReviewImageSurface(IRenderSurfaceFactory surfaces) : IDisposable
{
    /// <summary>The bytes per BGRA pixel.</summary>
    private const int PixelBytes = 4;

    /// <summary>The image currently uploaded.</summary>
    private PageImageSource _shown;

    /// <summary>The uploaded image.</summary>
    private IRenderSurface? _surface;

    /// <inheritdoc/>
    public void Dispose()
    {
        _surface?.Dispose();
        _surface = null;
        _shown = default;
    }

    /// <summary>Gets a surface for the image being reviewed.</summary>
    /// <param name="image">The image pixels.</param>
    /// <returns>The surface, or null until a preview is available.</returns>
    internal IRenderSurface? Show(PageImageSource image)
    {
        if (image == _shown)
        {
            return _surface;
        }

        Dispose();
        if (image.Pixels.IsEmpty)
        {
            return null;
        }

        _surface = surfaces.Create(image.Width, image.Height);
        if (_surface.Write(image, Copy))
        {
            _shown = image;
            return _surface;
        }

        Dispose();
        return null;
    }

    /// <summary>Copies one image into the surface, accounting for any row padding.</summary>
    /// <param name="target">The writable surface.</param>
    /// <param name="image">The decoded image.</param>
    /// <returns>Whether the image was copied.</returns>
    private static bool Copy(RenderTarget target, in PageImageSource image)
    {
        var row = image.Width * PixelBytes;
        for (var y = 0; y < image.Height; y++)
        {
            image.Pixels.Span.Slice(y * row, row).CopyTo(target.Pixels.Slice(y * target.Stride, row));
        }

        return true;
    }
}
