// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using BenchmarkDotNet.Attributes;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels.Output;
using HyperPdf.ViewModels.Preferences;
using HyperPdf.ViewModels.Tests;

namespace HyperPdf.Benchmarks;

/// <summary>Measures scan cleanup and OCR correction.</summary>
public class OfflineScanToolsBenchmarks
{
    /// <summary>The number of sides of the uncompressed scan.</summary>
    private const int ScanSide = 256;

    /// <summary>The confidence supplied by the recogniser for the misspelt word.</summary>
    private const float Confidence = 22F;

    /// <summary>The recognised word and its location on the page.</summary>
    private static readonly PageRect WordBounds = new(10, 10, 20, 15);

    /// <summary>The BMP page used as input for the scan cleanup.</summary>
    private PageImageSource _scanImage;

    /// <summary>The settings and files created for the run.</summary>
    private TestServices _test = null!;

    /// <summary>The document with embedded images.</summary>
    private IDocument _scan = null!;

    /// <summary>Creates the local inputs outside the measurement.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _test = new();
        _scan = Open("scan.pdf", TestPdf.CreateScan(new byte[ScanSide * ScanSide], ScanSide, ScanSide));
        _scanImage = ScanImageCleanup.Capture(_scan, 0, ScanSide, CancellationToken.None);
    }

    /// <summary>Closes the documents and removes their generated files.</summary>
    [GlobalCleanup]
    public void Cleanup()
    {
        _scan.Dispose();
        _test.Dispose();
    }

    /// <summary>Corrects a low-confidence word before writing the text layer.</summary>
    /// <returns>The corrected word count.</returns>
    [Benchmark]
    public int ReviewRecognizedWords()
    {
        using var review = new OcrReviewViewModel(_scan, 0, [new("w0rd", WordBounds, Confidence)]);
        review.SetText("word");
        return review.CorrectedWords().Count;
    }

    /// <summary>Straightens the scan and clears pale marks.</summary>
    /// <returns>The cleaned page image.</returns>
    [Benchmark]
    public PageImageSource CleanScannedPage() => ScanImageCleanup.Apply(_scanImage, 1F, true, CancellationToken.None);

    /// <summary>Renders a scan at the compact export resolution.</summary>
    /// <returns>The raster for the JPEG copy.</returns>
    [Benchmark]
    public PageImageSource CaptureCompactScan() => ScanImageCleanup.CaptureForExport(_scan, 0, false, CancellationToken.None);

    /// <summary>Renders a scan at the export resolution for text detail.</summary>
    /// <returns>The raster for the lossless copy.</returns>
    [Benchmark]
    public PageImageSource CaptureDetailedScan() => ScanImageCleanup.CaptureForExport(_scan, 0, true, CancellationToken.None);

    /// <summary>Opens a generated local fixture.</summary>
    /// <param name="name">The new file name.</param>
    /// <param name="bytes">The generated PDF.</param>
    /// <returns>The open PDF.</returns>
    private IDocument Open(string name, byte[] bytes) => _test.Services.Engine.Open(_test.CreateDocument(name, bytes), null);
}
