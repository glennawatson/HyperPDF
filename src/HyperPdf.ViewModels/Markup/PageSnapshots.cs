// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using HyperCodecs.Images.Png;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPresentation.Controls.Sheets;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Renders an area of a page sharply and encodes it as a PNG picture, as the Snapshot tool saves it.</summary>
public static class PageSnapshots
{
    /// <summary>How many pixels each page unit becomes, so a snapshot stays sharp when it is enlarged: 216 pixels an inch.</summary>
    private const float Scale = 3F;

    /// <summary>The longest side a snapshot may have, in pixels, so a huge page cannot ask for more memory than a picture needs.</summary>
    private const int MaximumSide = 8192;

    /// <summary>The bytes each rendered pixel takes.</summary>
    private const int PixelBytes = 4;

    /// <summary>Renders an area of a page and saves it to a PNG file. Nothing is written when the area is on no page or the document closed.</summary>
    /// <param name="path">The file.</param>
    /// <param name="document">The document.</param>
    /// <param name="area">The area, in page units from the page's top left corner.</param>
    public static void Save(string path, IDocument document, in SheetArea area)
    {
        var encoded = new ArrayBufferWriter<byte>();
        if (!Encode(document, area, encoded, CancellationToken.None))
        {
            return;
        }

        using var file = File.Create(path);
        file.Write(encoded.WrittenSpan);
    }

    /// <summary>Renders an area of a page and encodes it as a PNG, appended to a buffer the caller owns.</summary>
    /// <param name="document">The document.</param>
    /// <param name="area">The area, in page units from the page's top left corner.</param>
    /// <param name="destination">Where the PNG bytes go.</param>
    /// <param name="token">Stops the work.</param>
    /// <returns><see langword="true"/> when the picture was written; <see langword="false"/> when the area is on no page or the document is closed.</returns>
    public static bool Encode(IDocument document, SheetArea area, IBufferWriter<byte> destination, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(destination);
        if (!area.IsUsable || area.Sheet >= document.PageCount)
        {
            return false;
        }

        token.ThrowIfCancellationRequested();
        var scale = (float)Math.Min(Scale, MaximumSide / Math.Max(area.Width, area.Height));
        var width = Math.Max(1, (int)Math.Ceiling(area.Width * scale));
        var height = Math.Max(1, (int)Math.Ceiling(area.Height * scale));
        var stride = width * PixelBytes;
        var pixels = ArrayPool<byte>.Shared.Rent(stride * height);
        try
        {
            var info = new PageRenderInfo(area.Sheet, scale, PageRotation.None, (int)Math.Floor(area.X * scale), (int)Math.Floor(area.Y * scale), RenderFlags.Annotations);
            if (!document.Render(info, new(pixels, width, height, stride)))
            {
                return false;
            }

            PngEncoder.Encode(pixels.AsSpan(0, stride * height), new(width, height), stride, PngInputLayout.BlueGreenRedUnused8, false, destination, token);
            return true;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(pixels);
        }
    }
}
