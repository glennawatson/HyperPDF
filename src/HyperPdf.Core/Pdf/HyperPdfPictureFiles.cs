// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperCodecs.Images;
using HyperCodecs.Images.Jpeg;
using HyperPdfLibrary.Creation;
using HyperPdfLibrary.ImageFiles;

namespace HyperPdf.Engine;

/// <summary>
/// Reads a picture file into BGRA pixels, for a picture of a signature or any other picture the user brings in. PNG, GIF, BMP
/// and TIFF files are read by the library's picture file decoders, and JPEG, WebP and other raster formats by HyperCodecs.
/// </summary>
public static class HyperPdfPictureFiles
{
    /// <summary>The largest picture file read: 64 MiB, far more than a scan of a page needs.</summary>
    private const long MaxFileBytes = 64L * 1024 * 1024;

    /// <summary>The most pixels a picture may have: 64 million, an 8000 by 8000 scan.</summary>
    private const long MaxPixels = 64L * 1000 * 1000;

    /// <summary>The bytes of a BGRA pixel.</summary>
    private const int BgraBytes = 4;

    /// <summary>The components of an RGB sample.</summary>
    private const int RgbComponents = 3;

    /// <summary>The bits in a byte.</summary>
    private const int ByteBits = 8;

    /// <summary>The top bit of a byte, the first pixel of a one-bit row.</summary>
    private const int TopBit = 0x80;

    /// <summary>Reads a picture file.</summary>
    /// <param name="path">The file.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The picture, or <see langword="null"/> when the file is missing, too large, damaged or not a picture this reads.</returns>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static HyperPdfPicture? Read(string path, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        try
        {
            var file = new FileInfo(path);
            return file.Exists && file.Length <= MaxFileBytes ? Decode((ReadOnlyMemory<byte>)File.ReadAllBytes(path), cancellationToken) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or InvalidDataException or ArgumentException)
        {
            // A file that cannot be opened or decoded is not a picture the user can use; the caller says so.
            return null;
        }
    }

    /// <summary>Decodes the bytes of a picture file without copying its source buffer when backed by <see cref="ReadOnlyMemory{T}"/>.</summary>
    /// <param name="file">The file's bytes.</param>
    /// <param name="cancellationToken">Cancels the decode.</param>
    /// <returns>The picture, or <see langword="null"/> when the bytes are not a picture this reads or the picture is too large.</returns>
    /// <exception cref="InvalidDataException">The file is damaged, or uses a feature the decoders do not read.</exception>
    /// <exception cref="NotSupportedException">The format is not one the decoders read.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static HyperPdfPicture? Decode(ReadOnlyMemory<byte> file, CancellationToken cancellationToken)
    {
        var span = file.Span;
        var detected = PdfImageFiles.Detect(span);
        if (detected == PdfImageFileFormat.Jpeg)
        {
            return DecodeJpeg(file, cancellationToken);
        }

        return detected == PdfImageFileFormat.Unknown
            ? DecodeCodecImage(file, cancellationToken)
            : DecodePdfImage(span, cancellationToken);
    }

    /// <summary>Decodes the bytes of a picture file.</summary>
    /// <param name="file">The file's bytes.</param>
    /// <param name="cancellationToken">Cancels the decode.</param>
    /// <returns>The picture, or <see langword="null"/> when the bytes are not a picture this reads or the picture is too large.</returns>
    /// <exception cref="InvalidDataException">The file is damaged, or uses a feature the decoders do not read.</exception>
    /// <exception cref="NotSupportedException">The format is not one the decoders read.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static HyperPdfPicture? Decode(ReadOnlySpan<byte> file, CancellationToken cancellationToken)
    {
        var detected = PdfImageFiles.Detect(file);
        if (detected == PdfImageFileFormat.Jpeg)
        {
            return DecodeJpegSpan(file, cancellationToken);
        }

        return detected == PdfImageFileFormat.Unknown
            ? DecodeCodecImageSpan(file, cancellationToken)
            : DecodePdfImage(file, cancellationToken);
    }

    /// <summary>Decodes a PNG, GIF, BMP or TIFF file through the PDF image file decoders.</summary>
    /// <param name="file">The file's bytes.</param>
    /// <param name="cancellationToken">Cancels the decode.</param>
    /// <returns>The decoded picture, or <see langword="null"/> when oversized.</returns>
    private static HyperPdfPicture? DecodePdfImage(ReadOnlySpan<byte> file, CancellationToken cancellationToken)
    {
        if (IsKnownOversized(file, cancellationToken))
        {
            return null;
        }

        var image = PdfImageFiles.Decode(file, cancellationToken);
        if ((long)image.Width * image.Height > MaxPixels)
        {
            return null;
        }

        var pixels = new byte[image.Width * image.Height * BgraBytes];
        var source = image.Pixels.Span;
        for (var y = 0; y < image.Height; y++)
        {
            var row = source.Slice(y * image.RowBytes, image.RowBytes);
            var target = pixels.AsSpan(y * image.Width * BgraBytes, image.Width * BgraBytes);
            WriteRow(image.Format, row, target);
        }

        return new(pixels, image.Width, image.Height);
    }

    /// <summary>Checks header dimensions up front when HyperCodecs recognises the format, avoiding large intermediate buffers.</summary>
    /// <param name="file">The file's bytes.</param>
    /// <param name="cancellationToken">Cancels the header check.</param>
    /// <returns><see langword="true"/> when the header declares more than <see cref="MaxPixels"/>.</returns>
    private static bool IsKnownOversized(ReadOnlySpan<byte> file, CancellationToken cancellationToken)
    {
        try
        {
            var size = ImageDecoders.GetSize(file, cancellationToken);
            return (long)size.Width * size.Height > MaxPixels;
        }
        catch (Exception ex) when (ex is NotSupportedException or InvalidDataException or ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Decodes a grey or colour JPEG file without copying its backing memory. A CMYK file, as a press makes, is not read.</summary>
    /// <param name="file">The file's bytes.</param>
    /// <param name="cancellationToken">Cancels the decode.</param>
    /// <returns>The picture, or <see langword="null"/> when it cannot be read.</returns>
    private static HyperPdfPicture? DecodeJpeg(ReadOnlyMemory<byte> file, CancellationToken cancellationToken)
    {
        var info = JpegPdfImages.GetInformation(file.Span, cancellationToken);
        return info.Components is not (1 or RgbComponents) || (long)info.Size.Width * info.Size.Height > MaxPixels
            ? null
            : FinishCodecDecode(file, info.Size.Width, info.Size.Height, cancellationToken);
    }

    /// <summary>Decodes a grey or colour JPEG span after validating its header.</summary>
    /// <param name="file">The file's bytes.</param>
    /// <param name="cancellationToken">Cancels the decode.</param>
    /// <returns>The picture, or <see langword="null"/> when it cannot be read.</returns>
    private static HyperPdfPicture? DecodeJpegSpan(ReadOnlySpan<byte> file, CancellationToken cancellationToken)
    {
        var info = JpegPdfImages.GetInformation(file, cancellationToken);
        return info.Components is not (1 or RgbComponents) || (long)info.Size.Width * info.Size.Height > MaxPixels
            ? null
            : FinishCodecDecode(file.ToArray(), info.Size.Width, info.Size.Height, cancellationToken);
    }

    /// <summary>Decodes WebP and other raster formats supported by HyperCodecs without copying the source memory.</summary>
    /// <param name="file">The file's bytes.</param>
    /// <param name="cancellationToken">Cancels the decode.</param>
    /// <returns>The picture, or <see langword="null"/> when the image exceeds <see cref="MaxPixels"/>.</returns>
    private static HyperPdfPicture? DecodeCodecImage(ReadOnlyMemory<byte> file, CancellationToken cancellationToken)
    {
        var size = ImageDecoders.GetSize(file.Span, cancellationToken);
        return size.Width <= 0 || size.Height <= 0 || (long)size.Width * size.Height > MaxPixels
            ? null
            : FinishCodecDecode(file, size.Width, size.Height, cancellationToken);
    }

    /// <summary>Decodes WebP and other raster formats from a span after validating header dimensions.</summary>
    /// <param name="file">The file's bytes.</param>
    /// <param name="cancellationToken">Cancels the decode.</param>
    /// <returns>The picture, or <see langword="null"/> when the image exceeds <see cref="MaxPixels"/>.</returns>
    private static HyperPdfPicture? DecodeCodecImageSpan(ReadOnlySpan<byte> file, CancellationToken cancellationToken)
    {
        var size = ImageDecoders.GetSize(file, cancellationToken);
        return size.Width <= 0 || size.Height <= 0 || (long)size.Width * size.Height > MaxPixels
            ? null
            : FinishCodecDecode(file.ToArray(), size.Width, size.Height, cancellationToken);
    }

    /// <summary>Decodes an image via HyperCodecs and converts RGBA pixels to BGRA.</summary>
    /// <param name="file">The file's bytes.</param>
    /// <param name="width">The validated image width.</param>
    /// <param name="height">The validated image height.</param>
    /// <param name="cancellationToken">Cancels the decode.</param>
    /// <returns>The decoded BGRA picture.</returns>
    private static HyperPdfPicture FinishCodecDecode(ReadOnlyMemory<byte> file, int width, int height, CancellationToken cancellationToken)
    {
        var pixels = new byte[width * height * BgraBytes];
        _ = ImageDecoders.Decode(file, pixels, cancellationToken);
        SwapRedAndBlue(pixels);
        return new(pixels, width, height);
    }

    /// <summary>Converts RGBA pixels in place to BGRA pixels.</summary>
    /// <param name="pixels">The 4-byte-per-pixel buffer.</param>
    private static void SwapRedAndBlue(Span<byte> pixels)
    {
        for (var i = 0; i < pixels.Length; i += BgraBytes)
        {
            var red = pixels[i];
            pixels[i] = pixels[i + RgbComponents - 1];
            pixels[i + RgbComponents - 1] = red;
        }
    }

    /// <summary>Writes one row of a decoded picture as BGRA pixels with straight alpha.</summary>
    /// <param name="format">How the row's samples are laid out.</param>
    /// <param name="row">The row's samples.</param>
    /// <param name="target">Receives the row's pixels.</param>
    /// <exception cref="NotSupportedException">The format is not one a picture file decodes to.</exception>
    private static void WriteRow(PdfRasterFormat format, ReadOnlySpan<byte> row, Span<byte> target)
    {
        switch (format)
        {
            case PdfRasterFormat.Bgra32:
            {
                row[..target.Length].CopyTo(target);
                break;
            }

            case PdfRasterFormat.Rgb24:
            {
                for (var x = 0; x < target.Length / BgraBytes; x++)
                {
                    var sample = row.Slice(x * RgbComponents, RgbComponents);
                    WriteOpaque(target.Slice(x * BgraBytes, BgraBytes), sample[RgbComponents - 1], sample[1], sample[0]);
                }

                break;
            }

            case PdfRasterFormat.Gray8:
            {
                for (var x = 0; x < target.Length / BgraBytes; x++)
                {
                    WriteOpaque(target.Slice(x * BgraBytes, BgraBytes), row[x], row[x], row[x]);
                }

                break;
            }

            case PdfRasterFormat.Bilevel1:
            {
                for (var x = 0; x < target.Length / BgraBytes; x++)
                {
                    // A set bit is white.
                    var value = (row[x / ByteBits] & (TopBit >> (x % ByteBits))) != 0 ? byte.MaxValue : byte.MinValue;
                    WriteOpaque(target.Slice(x * BgraBytes, BgraBytes), value, value, value);
                }

                break;
            }

            default:
            {
                throw new NotSupportedException("The picture's pixel format is not known.");
            }
        }
    }

    /// <summary>Writes one opaque BGRA pixel.</summary>
    /// <param name="pixel">The four bytes of the pixel.</param>
    /// <param name="blue">The blue sample.</param>
    /// <param name="green">The green sample.</param>
    /// <param name="red">The red sample.</param>
    private static void WriteOpaque(Span<byte> pixel, byte blue, byte green, byte red)
    {
        pixel[0] = blue;
        pixel[1] = green;
        pixel[RgbComponents - 1] = red;
        pixel[BgraBytes - 1] = byte.MaxValue;
    }
}
