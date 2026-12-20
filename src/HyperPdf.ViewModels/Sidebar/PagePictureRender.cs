// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPdf.Core.Rendering;
using HyperPdf.ViewModels.Rendering;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Core.Rendering;

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>Renders the small picture of a page that the side panel shows.</summary>
public static class PagePictureRender
{
    /// <summary>The longest side of a picture, in pixels.</summary>
    private const int LongestSide = 160;

    /// <summary>The bytes of one pixel.</summary>
    private const int PixelBytes = 4;

    /// <summary>Renders a page with its annotations on white paper, then puts the page tone on it.</summary>
    /// <param name="document">The document.</param>
    /// <param name="page">The page.</param>
    /// <param name="tone">The page tone.</param>
    /// <param name="token">Stops the render before it starts.</param>
    /// <returns>The picture, or <see langword="null"/> when the render was stopped or gave nothing.</returns>
    public static ImagePixels? Render(IDocument document, int page, PageTone tone, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(tone);
        if (token.IsCancellationRequested || document.IsDisposed || (uint)page >= (uint)document.PageCount)
        {
            return null;
        }

        var size = document.GetPageSize(page);
        var scale = LongestSide / Math.Max(1, Math.Max(size.Width, size.Height));
        var width = Math.Max(1, (int)MathF.Ceiling(size.Width * scale));
        var height = Math.Max(1, (int)MathF.Ceiling(size.Height * scale));
        var stride = width * PixelBytes;
        var pixels = new byte[stride * height];
        pixels.AsSpan().Fill(byte.MaxValue);
        var target = new RenderTarget(pixels, width, height, stride);
        if (!document.Render(new(page, scale, PageRotation.None, 0, 0, RenderFlags.Annotations), target))
        {
            return null;
        }

        PageToneValues.ToSheetTone(tone).Apply(target);
        return new(width, height, pixels);
    }
}
