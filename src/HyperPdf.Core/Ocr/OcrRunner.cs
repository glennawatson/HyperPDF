// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using HyperCodecs.Imaging;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPresentation.Core.Rendering;

namespace HyperPdf.Core.Ocr;

/// <summary>
/// Gives scanned pages a searchable text layer: renders a page without text at scanning resolution, in strips so a page
/// never needs a full colour bitmap, converts it to greyscale, recognises the words and writes them back as invisible
/// text. Pages that already have text are left alone. The pixel buffers come from the shared pool.
/// </summary>
public static class OcrRunner
{
    /// <summary>The scanning resolution in dots per inch.</summary>
    private const float ScanDpi = 300;

    /// <summary>The points in an inch.</summary>
    private const float PointsPerInch = 72;

    /// <summary>The longest page side rendered, in pixels, so huge pages do not exhaust memory.</summary>
    private const int MaxSide = 8000;

    /// <summary>The rows rendered at a time.</summary>
    private const int StripRows = 256;

    /// <summary>The bytes in a BGRA pixel.</summary>
    private const int BytesPerPixel = 4;

    /// <summary>Recognises one page and writes its words onto it.</summary>
    /// <param name="document">The document.</param>
    /// <param name="writer">Writes the text layer, normally the same document.</param>
    /// <param name="engine">The recogniser.</param>
    /// <param name="pageIndex">The zero based page index.</param>
    /// <param name="words">A reusable list for the words; cleared first.</param>
    /// <returns>What happened.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static OcrPageResult RecognizePage(IDocument document, ITextLayerWriter writer, IOcrEngine engine, int pageIndex, List<OcrWord> words) =>
        RecognizePage(document, writer, engine, pageIndex, words, CancellationToken.None);

    /// <summary>Recognises one page and writes its words onto it.</summary>
    /// <param name="document">The document.</param>
    /// <param name="writer">Writes the text layer, normally the same document.</param>
    /// <param name="engine">The recogniser.</param>
    /// <param name="pageIndex">The zero based page index.</param>
    /// <param name="words">A reusable list for the words; cleared first.</param>
    /// <param name="cancellationToken">Stops the work between the strips rendered and before the words are recognised.</param>
    /// <returns>What happened.</returns>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static OcrPageResult RecognizePage(IDocument document, ITextLayerWriter writer, IOcrEngine engine, int pageIndex, List<OcrWord> words, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(writer);

        // The words go back to the page they were read from, even if pages are inserted, deleted or moved meanwhile.
        var pageToken = writer.GetPageToken(pageIndex);
        var status = RecognizeWords(document, engine, pageIndex, words, cancellationToken);
        return status == OcrPageStatus.Recognized ? WriteWords(writer, pageIndex, pageToken, words) : new(pageIndex, status, 0);
    }

    /// <summary>Writes recognised words onto the page they were read from, wherever that page is now.</summary>
    /// <param name="writer">Writes the text layer.</param>
    /// <param name="pageIndex">The zero based index the page had when it was read; reported in the result.</param>
    /// <param name="pageToken">The token from <see cref="ITextLayerWriter.GetPageToken"/>, taken before the page was read.</param>
    /// <param name="words">The words.</param>
    /// <returns>What happened; no words are written when the page is gone.</returns>
    public static OcrPageResult WriteWords(ITextLayerWriter writer, int pageIndex, long pageToken, List<OcrWord> words)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(words);
        var written = writer.AddTextLayerToPage(pageToken, CollectionsMarshal.AsSpan(words));
        return new(pageIndex, written > 0 ? OcrPageStatus.Recognized : OcrPageStatus.NoTextFound, written);
    }

    /// <summary>Writes recognised words onto a page as invisible text.</summary>
    /// <param name="writer">Writes the text layer.</param>
    /// <param name="pageIndex">The zero based page index.</param>
    /// <param name="words">The words.</param>
    /// <returns>What happened.</returns>
    public static OcrPageResult WriteWords(ITextLayerWriter writer, int pageIndex, List<OcrWord> words)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(words);
        var written = writer.AddTextLayer(pageIndex, CollectionsMarshal.AsSpan(words));
        return new(pageIndex, written > 0 ? OcrPageStatus.Recognized : OcrPageStatus.NoTextFound, written);
    }

    /// <summary>Gets the mean confidence of recognised words, from 0 to 100.</summary>
    /// <param name="words">The words.</param>
    /// <returns>The mean, or 0 when there are none.</returns>
    public static float AverageConfidence(List<OcrWord> words)
    {
        ArgumentNullException.ThrowIfNull(words);
        if (words.Count == 0)
        {
            return 0;
        }

        var total = 0F;
        foreach (var word in CollectionsMarshal.AsSpan(words))
        {
            total += word.Confidence;
        }

        return total / words.Count;
    }

    /// <summary>Recognises one page's words without writing them, so they can be checked first.</summary>
    /// <param name="document">The document.</param>
    /// <param name="engine">The recogniser.</param>
    /// <param name="pageIndex">The zero based page index.</param>
    /// <param name="words">A reusable list receiving the words; cleared first.</param>
    /// <returns><see cref="OcrPageStatus.Recognized"/> when words were found, otherwise why not.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static OcrPageStatus RecognizeWords(IDocument document, IOcrEngine engine, int pageIndex, List<OcrWord> words) =>
        RecognizeWords(document, engine, pageIndex, words, CancellationToken.None);

    /// <summary>Recognises one page's words without writing them, so they can be checked first.</summary>
    /// <param name="document">The document.</param>
    /// <param name="engine">The recogniser.</param>
    /// <param name="pageIndex">The zero based page index.</param>
    /// <param name="words">A reusable list receiving the words; cleared first.</param>
    /// <param name="cancellationToken">Stops the work between the strips rendered and before the words are recognised.</param>
    /// <returns><see cref="OcrPageStatus.Recognized"/> when words were found, otherwise why not.</returns>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static OcrPageStatus RecognizeWords(IDocument document, IOcrEngine engine, int pageIndex, List<OcrWord> words, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(words);
        words.Clear();
        if (!engine.IsAvailable)
        {
            return OcrPageStatus.Unavailable;
        }

        if (document.GetCharacterCount(pageIndex) > 0)
        {
            return OcrPageStatus.AlreadyHasText;
        }

        var size = document.GetPageSize(pageIndex);
        var scale = GetScale(size);
        var width = Math.Max(1, (int)MathF.Ceiling(size.Width * scale));
        var height = Math.Max(1, (int)MathF.Ceiling(size.Height * scale));
        var grey = ArrayPool<byte>.Shared.Rent(width * height);
        try
        {
            if (!RenderGrey(document, pageIndex, scale, width, height, grey, cancellationToken))
            {
                return OcrPageStatus.NotRendered;
            }

            cancellationToken.ThrowIfCancellationRequested();
            engine.Recognize(grey.AsSpan(0, width * height), width, height, scale, words);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(grey);
        }

        return words.Count == 0 ? OcrPageStatus.NoTextFound : OcrPageStatus.Recognized;
    }

    /// <summary>Gets the render scale for a page: scanning resolution, reduced for very large pages.</summary>
    /// <param name="size">The page size in points.</param>
    /// <returns>Pixels per point.</returns>
    private static float GetScale(PageSize size)
    {
        const float scale = ScanDpi / PointsPerInch;
        var longest = MathF.Max(size.Width, size.Height) * scale;
        return longest > MaxSide ? scale * MaxSide / longest : scale;
    }

    /// <summary>Renders a page strip by strip into a greyscale buffer.</summary>
    /// <param name="document">The document.</param>
    /// <param name="pageIndex">The page.</param>
    /// <param name="scale">Pixels per point.</param>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <param name="grey">The destination.</param>
    /// <param name="cancellationToken">Stops the work between strips.</param>
    /// <returns><see langword="false"/> when the page could not be rendered.</returns>
    private static bool RenderGrey(IDocument document, int pageIndex, float scale, int width, int height, byte[] grey, CancellationToken cancellationToken)
    {
        var stride = width * BytesPerPixel;
        var strip = ArrayPool<byte>.Shared.Rent(stride * StripRows);
        try
        {
            for (var top = 0; top < height; top += StripRows)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var rows = Math.Min(StripRows, height - top);
                var target = new RenderTarget(strip.AsSpan(0, stride * rows), width, rows, stride);
                if (!document.Render(new(pageIndex, scale, PageRotation.None, 0, top, RenderFlags.None), target))
                {
                    return false;
                }

                ImageLuma.FromBgra(strip.AsSpan(0, stride * rows), grey.AsSpan(top * width, rows * width));
            }

            return true;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(strip);
        }
    }
}
