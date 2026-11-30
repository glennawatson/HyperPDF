// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;

namespace HyperPdf.ViewModels.Output;

/// <summary>Renders a scanned page and makes a straightened image with a cleaner paper background.</summary>
internal static class ScanImageCleanup
{
    /// <summary>The preview's largest side.</summary>
    internal const int PreviewSize = 720;

    /// <summary>The longest side of a compact export.</summary>
    private const int CompactSize = 2400;

    /// <summary>The longest side of a detailed export, enough for an A3 page at 300 dpi.</summary>
    private const int DetailSize = 5000;

    /// <summary>Bytes per BGRA pixel.</summary>
    private const int PixelBytes = 4;

    /// <summary>The preview and compact export scale, in pixels per point.</summary>
    private const float CompactScale = 2F;

    /// <summary>The scale of a detailed export, in pixels per point.</summary>
    private const float DetailScale = 300F / 72F;

    /// <summary>Half of a distance.</summary>
    private const float Half = 0.5F;

    /// <summary>Degrees in a half turn.</summary>
    private const float HalfTurn = 180F;

    /// <summary>Pixels this bright or lighter are treated as paper.</summary>
    private const int PaperLevel = 225;

    /// <summary>The darkest brightness affected by paper cleaning.</summary>
    private const int InkLevel = 175;

    /// <summary>Captures a page at scan resolution, capped at a given size.</summary>
    /// <param name="document">The document.</param>
    /// <param name="page">The page to capture.</param>
    /// <param name="maximumSide">The longest pixel side to render.</param>
    /// <param name="token">Stops the render.</param>
    /// <returns>The source scan, or an empty picture when it could not be rendered.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static PageImageSource Capture(IDocument document, int page, int maximumSide, CancellationToken token) =>
        Capture(document, page, maximumSide, CompactScale, token);

    /// <summary>Renders at the resolution selected for the saved copy.</summary>
    /// <param name="document">The document.</param>
    /// <param name="page">The page to capture.</param>
    /// <param name="keepTextSharp">Whether to capture fine text detail.</param>
    /// <param name="token">Stops the render.</param>
    /// <returns>The source scan, or an empty picture when it could not be rendered.</returns>
    internal static PageImageSource CaptureForExport(IDocument document, int page, bool keepTextSharp, CancellationToken token) =>
        keepTextSharp ? Capture(document, page, DetailSize, DetailScale, token) : Capture(document, page, CompactSize, CompactScale, token);

    /// <summary>Applies the chosen small rotation and background cleanup.</summary>
    /// <param name="source">The original page pixels.</param>
    /// <param name="degrees">The clockwise rotation.</param>
    /// <param name="cleanPaper">Whether to reduce pale background noise.</param>
    /// <param name="token">Stops the work between rows.</param>
    /// <returns>The cleaned page pixels.</returns>
    internal static PageImageSource Apply(in PageImageSource source, float degrees, bool cleanPaper, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (source.Pixels.IsEmpty || (degrees == 0F && !cleanPaper))
        {
            return source;
        }

        var radians = degrees * MathF.PI / HalfTurn;
        var sin = MathF.Sin(radians);
        var cos = MathF.Cos(radians);
        var centreX = (source.Width - 1) * Half;
        var centreY = (source.Height - 1) * Half;
        var result = new byte[source.Pixels.Length];
        var stride = source.Width * PixelBytes;
        for (var y = 0; y < source.Height; y++)
        {
            token.ThrowIfCancellationRequested();
            var row = result.AsSpan(y * stride, stride);
            if (degrees == 0F)
            {
                source.Pixels.Span.Slice(y * stride, stride).CopyTo(row);
            }
            else
            {
                var startX = (sin * (y - centreY)) - (cos * centreX) + centreX;
                var startY = (cos * (y - centreY)) + (sin * centreX) + centreY;
                RotateRow(source, row, new(startX, startY, cos, -sin));
            }

            if (cleanPaper)
            {
                CleanRow(row);
            }
        }

        return new(result, source.Width, source.Height);
    }

    /// <summary>Copies the greys of a fully opaque image with equal colour channels.</summary>
    /// <param name="source">The cleaned BGRA pixels.</param>
    /// <param name="grey">Storage for one byte per pixel.</param>
    /// <param name="token">Stops the check between rows.</param>
    /// <returns>Whether the entire image can be stored losslessly as greyscale.</returns>
    internal static bool TryCopyOpaqueGrey(in PageImageSource source, Span<byte> grey, CancellationToken token)
    {
        var pixels = source.Pixels.Span;
        for (var row = 0; row < source.Height; row++)
        {
            token.ThrowIfCancellationRequested();
            var next = row * source.Width;
            if (!TryCopyGreyRow(pixels.Slice(next * PixelBytes, source.Width * PixelBytes), grey.Slice(next, source.Width)))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Renders an image at the selected scale and bounds.</summary>
    /// <param name="document">The document.</param>
    /// <param name="page">The page to capture.</param>
    /// <param name="maximumSide">The longest pixel side to render.</param>
    /// <param name="requestedScale">The selected pixels per point.</param>
    /// <param name="token">Stops the render.</param>
    /// <returns>The source scan, or an empty picture when it could not be rendered.</returns>
    private static PageImageSource Capture(IDocument document, int page, int maximumSide, float requestedScale, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var size = document.GetPageSize(page);
        var scale = Math.Min(requestedScale, maximumSide / Math.Max(size.Width, size.Height));
        var width = Math.Max(1, (int)MathF.Ceiling(size.Width * scale));
        var height = Math.Max(1, (int)MathF.Ceiling(size.Height * scale));
        var stride = width * PixelBytes;
        var pixels = new byte[stride * height];
        pixels.AsSpan().Fill(byte.MaxValue);
        return document.Render(new(page, scale, PageRotation.None, 0, 0, RenderFlags.None), new(pixels, width, height, stride))
            ? new(pixels, width, height)
            : default;
    }

    /// <summary>Checks for colour or transparency while copying a row's greys.</summary>
    /// <param name="bgra">The row's BGRA pixels.</param>
    /// <param name="grey">The destination row.</param>
    /// <returns>Whether the row is opaque greyscale.</returns>
    private static bool TryCopyGreyRow(ReadOnlySpan<byte> bgra, Span<byte> grey)
    {
        const int Red = 2;
        const int Alpha = 3;
        for (var x = 0; x < grey.Length; x++)
        {
            var start = x * PixelBytes;
            var value = bgra[start];
            if (value != bgra[start + 1] || value != bgra[start + Red] || bgra[start + Alpha] != byte.MaxValue)
            {
                return false;
            }

            grey[x] = value;
        }

        return true;
    }

    /// <summary>Resamples one rotated row from the original scan.</summary>
    /// <param name="source">The original scan.</param>
    /// <param name="destination">The destination row.</param>
    /// <param name="sample">The first sample and spacing in the original.</param>
    private static void RotateRow(in PageImageSource source, Span<byte> destination, RowSample sample)
    {
        var pixels = source.Pixels.Span;
        var stride = source.Width * PixelBytes;
        for (var x = 0; x < source.Width; x++)
        {
            var sx = sample.Left + (x * sample.Dx);
            var sy = sample.Top + (x * sample.Dy);
            var output = destination.Slice(x * PixelBytes, PixelBytes);
            if (sx < 0 || sy < 0 || sx > source.Width - 1 || sy > source.Height - 1)
            {
                output.Fill(byte.MaxValue);
                continue;
            }

            var x0 = (int)sx;
            var y0 = (int)sy;
            var x1 = Math.Min(x0 + 1, source.Width - 1);
            var y1 = Math.Min(y0 + 1, source.Height - 1);
            Sample(pixels, output, new((y0 * stride) + (x0 * PixelBytes), (y0 * stride) + (x1 * PixelBytes), (y1 * stride) + (x0 * PixelBytes), (y1 * stride) + (x1 * PixelBytes), sx - x0, sy - y0));
        }
    }

    /// <summary>Blends the adjacent scan pixels.</summary>
    /// <param name="pixels">The source image.</param>
    /// <param name="output">The sampled pixel.</param>
    /// <param name="quad">The source pixels and weights.</param>
    private static void Sample(ReadOnlySpan<byte> pixels, Span<byte> output, in SampleQuad quad)
    {
        for (var channel = 0; channel < PixelBytes; channel++)
        {
            var top = Lerp(pixels[quad.TopLeft + channel], pixels[quad.TopRight + channel], quad.X);
            var bottom = Lerp(pixels[quad.BottomLeft + channel], pixels[quad.BottomRight + channel], quad.X);
            output[channel] = (byte)Math.Clamp((int)MathF.Round(Lerp(top, bottom, quad.Y)), 0, byte.MaxValue);
        }
    }

    /// <summary>Blends two neighbouring samples.</summary>
    /// <param name="start">The first sample.</param>
    /// <param name="end">The second sample.</param>
    /// <param name="fraction">The weight of the second sample.</param>
    /// <returns>The interpolated value.</returns>
    private static float Lerp(float start, float end, float fraction) => start + ((end - start) * fraction);

    /// <summary>Lifts pale pixels to remove uneven paper colour while preserving darker ink.</summary>
    /// <param name="row">The pixel row to clean.</param>
    private static void CleanRow(Span<byte> row)
    {
        const int ColourChannels = 3;
        const int Red = 2;
        for (var x = 0; x < row.Length; x += PixelBytes)
        {
            var darkest = Math.Min(row[x], Math.Min(row[x + 1], row[x + Red]));
            if (darkest <= InkLevel)
            {
                continue;
            }

            var whiten = Math.Min(1F, (float)(darkest - InkLevel) / (PaperLevel - InkLevel));
            for (var channel = 0; channel < ColourChannels; channel++)
            {
                row[x + channel] = (byte)Lerp(row[x + channel], byte.MaxValue, whiten);
            }
        }
    }

    /// <summary>The source position and step of a rotated row.</summary>
    /// <param name="Left">The first horizontal source coordinate.</param>
    /// <param name="Top">The first vertical source coordinate.</param>
    /// <param name="Dx">The horizontal space between samples.</param>
    /// <param name="Dy">The vertical space between samples.</param>
    private readonly record struct RowSample(float Left, float Top, float Dx, float Dy);

    /// <summary>The neighbours and interpolation fractions of one sample.</summary>
    /// <param name="TopLeft">The top-left byte offset.</param>
    /// <param name="TopRight">The top-right byte offset.</param>
    /// <param name="BottomLeft">The bottom-left byte offset.</param>
    /// <param name="BottomRight">The bottom-right byte offset.</param>
    /// <param name="X">The horizontal interpolation fraction.</param>
    /// <param name="Y">The vertical interpolation fraction.</param>
    private readonly record struct SampleQuad(int TopLeft, int TopRight, int BottomLeft, int BottomRight, float X, float Y);
}
