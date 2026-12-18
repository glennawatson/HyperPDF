// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using BenchmarkDotNet.Attributes;
using HyperPdf.Core.Forms.Detection;
using HyperPdf.Core.Ocr;

namespace HyperPdf.Benchmarks;

/// <summary>Measures the per-pixel luminance passes that run over whole pages; allocations come from the EventPipe trace.</summary>
public class PixelRowBenchmarks
{
    /// <summary>The pixels in a page-sized buffer.</summary>
    private const int Pixels = 2000 * 3000;

    /// <summary>The bytes in a BGRA pixel.</summary>
    private const int BytesPerPixel = 4;

    /// <summary>A multiplier that spreads byte values in the generated pixels.</summary>
    private const int Spread = 31;

    /// <summary>The page pixels.</summary>
    private byte[] _bgra = null!;

    /// <summary>The luminance plane.</summary>
    private byte[] _luma = null!;

    /// <summary>Fills the buffers.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _bgra = new byte[Pixels * BytesPerPixel];
        for (var i = 0; i < _bgra.Length; i++)
        {
            _bgra[i] = (byte)(i * Spread);
        }

        _luma = new byte[Pixels];
    }

    /// <summary>The form finder's scalar luminance pass.</summary>
    [Benchmark]
    public void FormFinderLuminance() => DarkPixels.ToLuminance(_bgra, _luma);

    /// <summary>The OCR runner's grey pass, which is the same maths.</summary>
    [Benchmark]
    public void OcrGrey() => OcrRunner.ToGrey(_bgra, _luma);
}
