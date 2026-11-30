// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.Objects;
using HyperPdfLibrary.PageObjects;

namespace HyperPdfLibrary.Export;

/// <summary>
/// Takes the images a page draws out of a document as files. A JPEG or JPEG 2000 image is written as the document stores it,
/// so nothing is lost. A JBIG2 image is written as a JBIG2 file and a CCITT image as a TIFF, both with the coded data
/// untouched; when the CCITT coding has no TIFF form, or the image is inline, it is decoded like the rest. Any other image is
/// decoded and written as a PNG. An image drawn more than once is written once, and the images of forms the page draws are
/// included. Images the document cannot decode are left out.
/// </summary>
public static class PdfImageExtraction
{
    /// <summary>The deepest nesting of forms that is followed, so a form that draws itself cannot loop.</summary>
    private const int MaxFormDepth = 8;

    /// <summary>Gets the images a page draws.</summary>
    /// <param name="document">The document.</param>
    /// <param name="pageIndex">The zero-based page index.</param>
    /// <returns>The image files, in the order the page draws them.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The page does not exist.</exception>
    /// <exception cref="ObjectDisposedException">The document has been disposed.</exception>
    public static PdfExtractedFile[] GetImages(PdfDocument document, int pageIndex)
    {
        var files = new List<PdfExtractedFile>();
        var content = PdfDocumentPageContent.GetPageContent(document, pageIndex);
        var count = 0;
        CollectFrom(content, pageIndex, new([], files, 0, CancellationToken.None), ref count, 0);
        return [.. files];
    }

    /// <summary>Gets the images of every page in order, each image once even when several pages draw it.</summary>
    /// <param name="document">The document.</param>
    /// <param name="cancellationToken">Cancels the walk.</param>
    /// <returns>The image files, page by page.</returns>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static IAsyncEnumerable<PdfExtractedFile> GetImagesAsync(PdfDocument document, CancellationToken cancellationToken) =>
        GetImagesAsync(document, 0, cancellationToken);

    /// <summary>Gets each embedded image whose width and height meet a minimum pixel size.</summary>
    /// <param name="document">The document.</param>
    /// <param name="minimumPixels">The minimum width and height in pixels.</param>
    /// <param name="cancellationToken">Cancels the walk.</param>
    /// <returns>The matching image files, page by page.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The minimum size is negative.</exception>
    public static IAsyncEnumerable<PdfExtractedFile> GetImagesAsync(PdfDocument document, int minimumPixels, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minimumPixels);
        return WalkAsync(document, minimumPixels, cancellationToken);
    }

    /// <summary>Makes a file from one image object of a page: the stored JPEG, JPEG 2000, JBIG2 or CCITT data as it is, or a PNG of the decoded pixels.</summary>
    /// <param name="image">The image object.</param>
    /// <param name="content">The page content the image was read from, whose resources its colour space may name.</param>
    /// <param name="pageIndex">The zero-based page, for the file's name.</param>
    /// <returns>The file, or <see langword="null"/> when the image cannot be decoded.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static PdfExtractedFile? GetImage(PdfImageObject image, PdfPageContent content, int pageIndex)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(content);
        return Encode(image, content.Resources) is { } file ? new(pageIndex, Name(pageIndex, 1, file.Extension), PdfExtractedFileKind.Image, file.Data) : null;
    }

    /// <summary>Walks the distinct images on the document's pages.</summary>
    /// <param name="document">The document.</param>
    /// <param name="minimumPixels">The minimum width and height.</param>
    /// <param name="cancellationToken">Cancels the walk.</param>
    /// <returns>The matching images, page by page.</returns>
    private static async IAsyncEnumerable<PdfExtractedFile> WalkAsync(PdfDocument document, int minimumPixels, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        HashSet<PdfObjectId> seen = [];
        var files = new List<PdfExtractedFile>();
        var walk = new ImageWalk(seen, files, minimumPixels, cancellationToken);
        for (var page = 0; page < document.PageCount; page++)
        {
            await PdfDocumentPages.PrefetchPageAsync(document, page, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            files.Clear();
            var content = PdfDocumentPageContent.GetPageContent(document, page);
            var count = 0;
            CollectFrom(content, page, walk, ref count, 0);
            foreach (var file in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return file;
            }
        }
    }

    /// <summary>Collects the images of one content, and of the forms it draws.</summary>
    /// <param name="content">The page or form content.</param>
    /// <param name="pageIndex">The page.</param>
    /// <param name="walk">The output, filter and cancellation state.</param>
    /// <param name="count">The images taken on this page so far, for naming.</param>
    /// <param name="depth">How many forms deep this content is.</param>
    private static void CollectFrom(PdfPageContent content, int pageIndex, in ImageWalk walk, ref int count, int depth)
    {
        foreach (var item in content.Objects)
        {
            walk.CancellationToken.ThrowIfCancellationRequested();
            if (item is PdfImageObject image && (walk.MinimumPixels == 0 || Math.Min(image.Width, image.Height) >= walk.MinimumPixels)
                && Encode(image, content.Resources) is { } file)
            {
                if (image.Stream is { Id.IsValid: true } stream && !walk.Seen.Add(stream.Id))
                {
                    continue;
                }

                count++;
                walk.Files.Add(new(pageIndex, Name(pageIndex, count, file.Extension), PdfExtractedFileKind.Image, file.Data));
            }
            else if (item is PdfFormObject form && depth < MaxFormDepth)
            {
                CollectFrom(form.GetContent(), pageIndex, walk, ref count, depth + 1);
            }
        }
    }

    /// <summary>Makes the file of an image.</summary>
    /// <param name="image">The image object.</param>
    /// <param name="resources">The resources the image's colour space may name.</param>
    /// <returns>The file's extension and bytes; <see langword="null"/> when the image cannot be read.</returns>
    private static ImageFile? Encode(PdfImageObject image, PdfDictionary? resources)
    {
        var last = image.Filters.Count > 0 ? image.Filters[^1].ToKnownName() : KnownName.None;
        var stored = last switch
        {
            KnownName.DCTDecode or KnownName.DCT => new ImageFile("jpg", image.GetDecodedData()),
            KnownName.JPXDecode => new("jp2", image.GetDecodedData()),
            KnownName.JBIG2Decode => Wrap("jb2", PdfStoredImageFiles.TryMakeJbig2(image)),
            KnownName.CCITTFaxDecode or KnownName.CCF => Wrap("tif", PdfStoredImageFiles.TryMakeCcittTiff(image)),
            _ => (ImageFile?)null,
        };

        if (stored is { } file)
        {
            return file;
        }

        var pixels = image.DecodePixels(resources);
        return pixels is null || pixels.Pixels.Length == 0 || pixels.UnsupportedCodec != Filters.PdfImageCodec.None ? null : new("png", PdfPngWriter.Encode(pixels));
    }

    /// <summary>Pairs wrapped data with its extension.</summary>
    /// <param name="extension">The extension without a dot.</param>
    /// <param name="data">The wrapped bytes, or <see langword="null"/> when the data could not be wrapped.</param>
    /// <returns>The file, or <see langword="null"/>.</returns>
    private static ImageFile? Wrap(string extension, byte[]? data) => data is null ? null : new ImageFile(extension, data);

    /// <summary>Names an image file.</summary>
    /// <param name="pageIndex">The zero-based page.</param>
    /// <param name="number">The image's number on the page, from 1.</param>
    /// <param name="extension">The extension without a dot.</param>
    /// <returns>The name.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string Name(int pageIndex, int number, string extension) =>
        string.Create(CultureInfo.InvariantCulture, $"page-{pageIndex + 1}-image-{number}.{extension}");

    /// <summary>An image's extension and bytes.</summary>
    /// <param name="Extension">The extension without a dot.</param>
    /// <param name="Data">The bytes.</param>
    private readonly record struct ImageFile(string Extension, byte[] Data);

    /// <summary>The inputs and outputs of one image walk.</summary>
    /// <param name="Seen">The image streams already exported.</param>
    /// <param name="Files">The output files for the current page.</param>
    /// <param name="MinimumPixels">The minimum width and height.</param>
    /// <param name="CancellationToken">Cancels the walk.</param>
    [System.Diagnostics.DebuggerDisplay("ImageWalk: {Seen.Count} exported, minimum {MinimumPixels} pixels")]
    private readonly record struct ImageWalk(HashSet<PdfObjectId> Seen, List<PdfExtractedFile> Files, int MinimumPixels, CancellationToken CancellationToken);
}
