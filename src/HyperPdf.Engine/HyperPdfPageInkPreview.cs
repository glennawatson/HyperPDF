// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Diagnostics;
using HyperPdf.Core.Documents;
using HyperPdfLibrary.Content;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.Graphics.Colors;
using HyperPdfLibrary.Rendering;

namespace HyperPdf.Engine;

/// <summary>Renders a greyscale proof for each ink and totals their coverage.</summary>
/// <param name="owner">The open PDF.</param>
[DebuggerDisplay("HyperPdfPageInkPreview")]
internal sealed class HyperPdfPageInkPreview(HyperPdfDocument owner) : IPageInkPreview
{
    /// <summary>Proof size along the longest side.</summary>
    private const int MaximumSide = 720;

    /// <summary>Bytes per BGRA pixel.</summary>
    private const int PixelBytes = 4;

    /// <summary>A whole page expressed as a percentage.</summary>
    private const int Percent = 100;

    /// <inheritdoc/>
    public IDocument Document => owner;

    /// <inheritdoc/>
    public async Task<string[]> ReadInksAsync(int page, CancellationToken cancellationToken)
    {
        var painted = await PdfDocumentColorants.GetPageColorantsAsync(owner.Document, page, cancellationToken).ConfigureAwait(false);
        List<string> inks = [ContentColorants.Cyan, ContentColorants.Magenta, ContentColorants.Yellow, ContentColorants.Black];
        foreach (var ink in painted)
        {
            if (ink.Kind == PdfColorantKind.Spot && ink.Name != ContentColorants.All)
            {
                inks.Add(ink.Name);
            }
        }

        return [.. inks];
    }

    /// <inheritdoc/>
    public async Task<PageInkProof> ShowAsync(int page, string[] inks, string? plate, int limit, CancellationToken cancellationToken)
    {
        var size = owner.GetPageSize(page);
        var scale = MaximumSide / Math.Max(size.Width, size.Height);
        var width = Math.Max(1, (int)MathF.Ceiling(size.Width * scale));
        var height = Math.Max(1, (int)MathF.Ceiling(size.Height * scale));
        var pixels = new byte[width * height * PixelBytes];
        var request = new PdfTileRequest(page, scale, 0, 0, 0, PdfRenderFlags.None);
        if (plate is not null)
        {
            var rendered = await RenderAsync(owner.Document, request, new(pixels, width, height), plate, cancellationToken).ConfigureAwait(false);
            return rendered ? new(new(pixels, width, height), 0, 0) : default;
        }

        var count = width * height;
        var totals = ArrayPool<int>.Shared.Rent(count);
        try
        {
            totals.AsSpan(0, count).Clear();
            foreach (var ink in inks)
            {
                if (!await RenderAsync(owner.Document, request, new(pixels, width, height), ink, cancellationToken).ConfigureAwait(false))
                {
                    return default;
                }

                AddPlate(pixels, totals.AsSpan(0, count), cancellationToken);
            }

            return Highlight(pixels, totals.AsSpan(0, count), width, limit, cancellationToken);
        }
        finally
        {
            ArrayPool<int>.Shared.Return(totals);
        }
    }

    /// <summary>Renders a plate into a fresh white background.</summary>
    /// <param name="document">The open PDF.</param>
    /// <param name="request">The page to draw.</param>
    /// <param name="target">The reusable buffer and dimensions.</param>
    /// <param name="ink">The ink to draw.</param>
    /// <param name="token">Cancels the render.</param>
    /// <returns>Whether the page was drawn.</returns>
    private static async Task<bool> RenderAsync(PdfDocument document, PdfTileRequest request, ProofTarget target, string ink, CancellationToken token)
    {
        using var renderer = new PdfPageRenderer(document, PdfRenderOptions.Default with { SimulateOverprint = true, ProofColorant = ink });
        target.Pixels.AsSpan().Fill(byte.MaxValue);
        return await renderer.RenderAsync(request, target.Pixels, target.Width, target.Height, target.Width * PixelBytes, token).ConfigureAwait(false);
    }

    /// <summary>Adds a plate's tints to the combined coverage.</summary>
    /// <param name="pixels">The greyscale plate.</param>
    /// <param name="totals">The coverage at each pixel.</param>
    /// <param name="token">Cancels the counting.</param>
    private static void AddPlate(ReadOnlySpan<byte> pixels, Span<int> totals, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        for (var i = 0; i < totals.Length; i++)
        {
            totals[i] += byte.MaxValue - pixels[i * PixelBytes];
        }
    }

    /// <summary>Draws excess ink in orange and calculates the coverage figures.</summary>
    /// <param name="pixels">The output preview pixels.</param>
    /// <param name="totals">The summed plate tints.</param>
    /// <param name="width">The page pixel width.</param>
    /// <param name="limit">The amount of ink allowed as a percentage.</param>
    /// <param name="token">Cancels the counting.</param>
    /// <returns>The page and its measured coverage in the proof.</returns>
    private static PageInkProof Highlight(byte[] pixels, ReadOnlySpan<int> totals, int width, int limit, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        const int MaximumShade = 120;
        const uint HighlightOrange = 0xffe17a27;
        const uint White = 0xff000000;
        const uint GreyChannels = 0x010101;
        var output = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(pixels.AsSpan());
        var highest = 0;
        var over = 0;
        var threshold = limit * (double)byte.MaxValue / Percent;
        for (var i = 0; i < totals.Length; i++)
        {
            var ink = totals[i];
            highest = Math.Max(ink, highest);
            if (ink > threshold)
            {
                output[i] = HighlightOrange;
                over++;
                continue;
            }

            output[i] = White | ((uint)(byte.MaxValue - Math.Min(ink, MaximumShade)) * GreyChannels);
        }

        var peak = (int)Math.Round(highest * (double)Percent / byte.MaxValue);
        return new(new(pixels, width, totals.Length / width), peak, over * (double)Percent / totals.Length);
    }

    /// <summary>The image buffer and dimensions reused from one plate to the next.</summary>
    /// <param name="Pixels">The BGRA pixel buffer.</param>
    /// <param name="Width">The pixel width.</param>
    /// <param name="Height">The pixel height.</param>
    private readonly record struct ProofTarget(byte[] Pixels, int Width, int Height);
}
