// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;

namespace HyperPdf.ViewModels.Preferences;

/// <summary>Draws the part of a page a recognised word came from.</summary>
internal static class OcrReviewPictures
{
    /// <summary>The scale that keeps small word images legible.</summary>
    private const float PreviewScale = 3F;

    /// <summary>How many points of context the preview shows on each side.</summary>
    private const float PreviewMargin = 4F;

    /// <summary>Limits the largest preview dimension.</summary>
    private const int MaximumPreviewSide = 768;

    /// <summary>Bytes per BGRA pixel.</summary>
    private const int PixelBytes = 4;

    /// <summary>Renders an unmodified part of the scan into a small image.</summary>
    /// <param name="document">The scanned document.</param>
    /// <param name="page">The page being reviewed.</param>
    /// <param name="area">The group of pixels to show, in page points.</param>
    /// <param name="token">Stops the preview render.</param>
    /// <returns>The image of the original text.</returns>
    internal static PageImageSource RenderCrop(IDocument document, int page, PageRect area, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var size = document.GetPageSize(page);
        var left = Math.Max(0, area.Left - PreviewMargin);
        var top = Math.Max(0, area.Top - PreviewMargin);
        var width = Math.Max(1, Math.Min(size.Width, area.Right + PreviewMargin) - left);
        var height = Math.Max(1, Math.Min(size.Height, area.Bottom + PreviewMargin) - top);
        var scale = Math.Min(PreviewScale, MaximumPreviewSide / Math.Max(width, height));
        var pixelsWide = Math.Max(1, (int)MathF.Ceiling(width * scale));
        var pixelsHigh = Math.Max(1, (int)MathF.Ceiling(height * scale));
        var stride = pixelsWide * PixelBytes;
        var pixels = new byte[stride * pixelsHigh];
        var info = new PageRenderInfo(page, scale, PageRotation.None, (int)(left * scale), (int)(top * scale), RenderFlags.None);
        return document.Render(info, new(pixels, pixelsWide, pixelsHigh, stride)) ? new(pixels, pixelsWide, pixelsHigh) : default;
    }
}
