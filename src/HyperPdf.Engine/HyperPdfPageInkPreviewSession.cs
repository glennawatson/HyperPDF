// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Diagnostics;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.Rendering;

namespace HyperPdf.Engine;

/// <summary>Renders a greyscale proof for each ink and totals their coverage.</summary>
[DebuggerDisplay("HyperPdfPageInkPreviewSession: page {_request.PageIndex}")]
internal sealed class HyperPdfPageInkPreviewSession : IPageInkPreviewSession
{
    /// <summary>Proof size along the longest side.</summary>
    private const int MaximumSide = 720;

    /// <summary>Bytes per BGRA pixel.</summary>
    private const int PixelBytes = 4;

    /// <summary>A whole page expressed as a percentage.</summary>
    private const int Percent = 100;

    /// <summary>The open PDF.</summary>
    private readonly PdfDocument _document;

    /// <summary>The source page and the output scale.</summary>
    private readonly PdfTileRequest _request;

    /// <summary>The pixel width of the preview.</summary>
    private readonly int _width;

    /// <summary>The pixel height of the preview.</summary>
    private readonly int _height;

    /// <summary>The inks included in combined coverage.</summary>
    private readonly string[] _inks;

    /// <summary>Serialises access to the cached plates and published image.</summary>
    private readonly Lock _gate = new();

    /// <summary>One byte of ink coverage per pixel, retained for each ink used by the dialog.</summary>
    private readonly Dictionary<string, byte[]> _plates = [with(StringComparer.Ordinal)];

    /// <summary>The combined coverage, after the dialog first requests it.</summary>
    private int[]? _totals;

    /// <summary>The last published proof, reused when the choices are unchanged.</summary>
    private ShownProof? _shown;

    /// <summary>Initializes a new instance of the <see cref="HyperPdfPageInkPreviewSession"/> class.</summary>
    /// <param name="document">The open PDF.</param>
    /// <param name="page">The page being previewed.</param>
    /// <param name="size">The page size in points.</param>
    /// <param name="inks">The inks to include in combined coverage.</param>
    internal HyperPdfPageInkPreviewSession(PdfDocument document, int page, PageSize size, string[] inks)
    {
        _document = document;
        _inks = inks;
        var scale = MaximumSide / Math.Max(size.Width, size.Height);
        _width = Math.Max(1, (int)MathF.Ceiling(size.Width * scale));
        _height = Math.Max(1, (int)MathF.Ceiling(size.Height * scale));
        _request = new(page, scale, 0, 0, 0, PdfRenderFlags.None);
    }

    /// <inheritdoc/>
    public async Task<PageInkProof> ShowAsync(string? plate, int limit, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (_shown is { } shown && shown.Plate == plate && shown.Limit == limit)
            {
                return shown.Proof;
            }
        }

        var result = plate is null
            ? await ShowCombinedAsync(limit, cancellationToken).ConfigureAwait(false)
            : await ShowPlateAsync(plate, cancellationToken).ConfigureAwait(false);
        if (result.Image.Pixels.IsEmpty)
        {
            return result;
        }

        lock (_gate)
        {
            _shown = new(plate, limit, result);
        }

        return result;
    }

    /// <summary>Adds a plate's tints to the combined coverage.</summary>
    /// <param name="plate">The ink coverage of each pixel.</param>
    /// <param name="totals">The coverage at each pixel.</param>
    /// <param name="token">Cancels the counting.</param>
    private static void AddPlate(ReadOnlySpan<byte> plate, Span<int> totals, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        for (var i = 0; i < totals.Length; i++)
        {
            totals[i] += plate[i];
        }
    }

    /// <summary>Reads and retains each plate on first use.</summary>
    /// <param name="ink">The ink to draw.</param>
    /// <param name="token">Cancels the render.</param>
    /// <returns>The ink coverage of each pixel.</returns>
    private async Task<byte[]?> GetPlateAsync(string ink, CancellationToken token)
    {
        lock (_gate)
        {
            if (_plates.TryGetValue(ink, out var cached))
            {
                return cached;
            }
        }

        var count = _width * _height;
        var pixels = ArrayPool<byte>.Shared.Rent(count * PixelBytes);
        try
        {
            using var renderer = new PdfPageRenderer(_document, PdfRenderOptions.Default with { SimulateOverprint = true, ProofColorant = ink });
            var target = pixels.AsMemory(0, count * PixelBytes);
            target.Span.Fill(byte.MaxValue);
            if (!await renderer.RenderAsync(_request, target, _width, _height, _width * PixelBytes, token).ConfigureAwait(false))
            {
                return null;
            }

            var plate = new byte[count];
            for (var i = 0; i < plate.Length; i++)
            {
                plate[i] = (byte)(byte.MaxValue - pixels[i * PixelBytes]);
            }

            lock (_gate)
            {
                _plates[ink] = plate;
            }

            return plate;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(pixels);
        }
    }

    /// <summary>Shows one plate in greyscale.</summary>
    /// <param name="ink">The ink to show.</param>
    /// <param name="token">Cancels the render.</param>
    /// <returns>The plate preview.</returns>
    private async Task<PageInkProof> ShowPlateAsync(string ink, CancellationToken token) =>
        await GetPlateAsync(ink, token).ConfigureAwait(false) is { } plate ? ShowPlate(plate) : default;

    /// <summary>Converts the cached ink bytes to an opaque preview.</summary>
    /// <param name="plate">The ink coverage of each pixel.</param>
    /// <returns>The plate preview.</returns>
    private PageInkProof ShowPlate(byte[] plate)
    {
        const uint OpaqueAlpha = 0xff000000;
        const uint GreyChannels = 0x010101;
        var pixels = new byte[plate.Length * PixelBytes];
        var colours = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(pixels.AsSpan());
        for (var i = 0; i < plate.Length; i++)
        {
            colours[i] = OpaqueAlpha | ((uint)(byte.MaxValue - plate[i]) * GreyChannels);
        }

        return new(new(pixels, _width, _height), 0, 0);
    }

    /// <summary>Reuses the summed ink coverage when the limit is changed.</summary>
    /// <param name="limit">The coverage limit.</param>
    /// <param name="token">Cancels the proof.</param>
    /// <returns>The combined preview.</returns>
    private async Task<PageInkProof> ShowCombinedAsync(int limit, CancellationToken token)
    {
        int[]? totals;
        lock (_gate)
        {
            totals = _totals;
        }

        if (totals is null)
        {
            totals = new int[_width * _height];
            foreach (var ink in _inks)
            {
                if (await GetPlateAsync(ink, token).ConfigureAwait(false) is not { } plate)
                {
                    return default;
                }

                AddPlate(plate, totals, token);
            }

            lock (_gate)
            {
                _totals = totals;
            }
        }

        return Highlight(totals, limit, token);
    }

    /// <summary>Draws excess ink in orange and calculates the coverage figures.</summary>
    /// <param name="totals">The summed plate tints.</param>
    /// <param name="limit">The amount of ink allowed as a percentage.</param>
    /// <param name="token">Cancels the counting.</param>
    /// <returns>The page and its measured coverage in the proof.</returns>
    private PageInkProof Highlight(ReadOnlySpan<int> totals, int limit, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        const uint HighlightOrange = 0xffe17a27;
        const uint OpaqueAlpha = 0xff000000;
        const uint GreyChannels = 0x010101;
        var pixels = new byte[totals.Length * PixelBytes];
        var output = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(pixels.AsSpan());
        var highest = 0;
        var over = 0;
        var threshold = limit * (double)byte.MaxValue / Percent;
        var shadePerInk = threshold > 0 ? byte.MaxValue / threshold : 0;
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

            output[i] = OpaqueAlpha | ((byte.MaxValue - (uint)Math.Round(ink * shadePerInk)) * GreyChannels);
        }

        var peak = (int)Math.Round(highest * (double)Percent / byte.MaxValue);
        return new(new(pixels, _width, _height), peak, over * (double)Percent / totals.Length);
    }

    /// <summary>The most recently shown proof.</summary>
    /// <param name="Plate">The selected ink, or null for combined coverage.</param>
    /// <param name="Limit">The combined coverage threshold.</param>
    /// <param name="Proof">The published image and figures.</param>
    private sealed record ShownProof(string? Plate, int Limit, PageInkProof Proof);
}
