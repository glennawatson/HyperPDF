// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using BenchmarkDotNet.Attributes;
using HyperPdf.Core.Documents;
using HyperPdf.Engine;
using HyperPdf.TestAssets;
using HyperPdfLibrary;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.Fonts;
using HyperPdfLibrary.IO;

namespace HyperPdf.Benchmarks;

/// <summary>Measures the additional offline inspection for a file that uses an unsupported security handler.</summary>
public class HyperPdfAdeptOpenBenchmarks
{
    /// <summary>The viewer's ordinary open options.</summary>
    private readonly PdfOpenOptions _options = new() { Source = PdfSourceKind.Stream, FontFactory = PdfFontLoader.Load, DrawingServices = BenchmarkDrawing.CreateServices() };

    /// <summary>The viewer engine using those drawing services.</summary>
    private HyperPdfEngine _engine = null!;

    /// <summary>The generated test file, with no protected pages or private credentials.</summary>
    private string _path = string.Empty;

    /// <summary>Gets or sets the synthetic filter used by the fixture.</summary>
    [Params("EBX_HANDLER", "OtherHandler")]
    public string Filter { get; set; } = "EBX_HANDLER";

    /// <summary>Creates the fixture outside the measurement.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _path = Path.Combine(Path.GetTempPath(), $"hyperpdf-adept-{Guid.NewGuid():N}.pdf");
        File.WriteAllBytes(_path, MiniPdf.BuildWithUnsupportedSecurityHandler(Filter));
        _engine = new(_options.FontFactory, TimeProvider.System, _options.DrawingServices!);
    }

    /// <summary>Deletes the generated PDF.</summary>
    [GlobalCleanup]
    public void Cleanup() => File.Delete(_path);

    /// <summary>Opens the file and maps the original library error without inspecting the licence.</summary>
    /// <returns>The open error, or Unknown if the file unexpectedly opens.</returns>
    [Benchmark(Baseline = true)]
    public DocumentOpenError OpenWithoutLicenceCheck()
    {
        try
        {
            using var document = PdfDocumentReader.OpenWith(Path.GetFullPath(_path), _options);
            return DocumentOpenError.Unknown;
        }
        catch (PdfException error)
        {
            return DocumentOpening.CreateOpenException(error, _path).Error;
        }
    }

    /// <summary>Opens the file through the viewer's ADEPT-aware engine.</summary>
    /// <returns>The open error, or Unknown if the file unexpectedly opens.</returns>
    [Benchmark]
    public DocumentOpenError OpenWithLicenceCheck()
    {
        try
        {
            using var document = _engine.Open(_path, null);
            return DocumentOpenError.Unknown;
        }
        catch (DocumentOpenException error)
        {
            return error.Error;
        }
    }
}
