// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using BenchmarkDotNet.Attributes;
using HyperPdf.Core.Creation;
using HyperPdf.Core.Documents;
using HyperPdf.Engine;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels;
using HyperPdf.ViewModels.Tests;
using HyperPdf.ViewModels.Viewing;
using HyperPdfLibrary.Fonts.Embedding;
using ReactiveUI.Primitives;

namespace HyperPdf.Benchmarks;

/// <summary>Measures the local PDF and embedded-image exports.</summary>
public class OfflinePdfExportBenchmarks
{
    /// <summary>The number of pages to split.</summary>
    private const int PageCount = 8;

    /// <summary>The number of pages in each split part.</summary>
    private const int PartSize = 2;

    /// <summary>The number of sides of the uncompressed scan.</summary>
    private const int ScanSide = 256;

    /// <summary>The settings and files created for the run.</summary>
    private TestServices _test = null!;

    /// <summary>The many-page source for read operations.</summary>
    private IDocument _source = null!;

    /// <summary>The document with embedded images.</summary>
    private IDocument _scan = null!;

    /// <summary>The native clipboard text as received by the creation tool.</summary>
    private string _clipboard = string.Empty;

    /// <summary>The local source file reused by the file operations.</summary>
    private string _path = string.Empty;

    /// <summary>The output folder used for a single benchmark operation.</summary>
    private string _output = string.Empty;

    /// <summary>Creates the local inputs outside the measurement.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _test = new();
        _path = _test.CreateDocument("source.pdf", PageCount);
        _source = _test.Services.Engine.Open(_path, null);
        _scan = Open("scan.pdf", TestPdf.CreateScan(new byte[ScanSide * ScanSide], ScanSide, ScanSide));

        _clipboard = string.Join('\n', Enumerable.Repeat("The quick brown fox jumps over the lazy dog.", PageCount));
        _output = Path.Combine(_test.Directory, "output");
        _ = Directory.CreateDirectory(_output);
    }

    /// <summary>Closes the documents and removes their generated files.</summary>
    [GlobalCleanup]
    public void Cleanup()
    {
        _source.Dispose();
        _scan.Dispose();
        _test.Dispose();
    }

    /// <summary>Saves two-page parts of the source PDF.</summary>
    /// <returns>The part count.</returns>
    [Benchmark]
    public async Task<int> SplitPdfIntoParts()
    {
        var manager = DocumentFeature<IPageManagementSource>.Get(_source)!.PageManager;
        var result = await PageManagementViewModel.WriteSplitAsync(manager, _output, "part", PageCount, new(PartSize, false), null, CancellationToken.None).ConfigureAwait(false);
        foreach (var path in Directory.EnumerateFiles(_output, "part-*.pdf"))
        {
            File.Delete(path);
        }

        return result.Written;
    }

    /// <summary>Extracts the embedded scan image.</summary>
    /// <returns>The number of extracted images.</returns>
    [Benchmark]
    public Task<int> ExtractEmbeddedImages() =>
        DocumentFeature<IEmbeddedImageExporter>.Get(_scan)!.ExportAsync(1, static (_, _, _) => Task.CompletedTask, CancellationToken.None);

    /// <summary>Writes a new PDF from copied text.</summary>
    /// <returns>The new page count.</returns>
    [Benchmark]
    public async Task<int> CreatePdfFromClipboard()
    {
        await using var output = new MemoryStream();
        var created = await MainViewModel.WriteClipboardPdf(_clipboard, output).ToTask(CancellationToken.None).ConfigureAwait(false);
        return created.PageCount;
    }

    /// <summary>Writes the same clipboard text via the previous path that passed a copy of the bundled font file.</summary>
    /// <returns>The new page count.</returns>
    [Benchmark]
    public async Task<int> CreatePdfFromClipboardWithFontFile()
    {
        var lines = _clipboard.ReplaceLineEndings("\n").Split('\n');
        var blocks = new CreationBlock[lines.Length];
        for (var i = 0; i < lines.Length; i++)
        {
            blocks[i] = new CreationParagraph(lines[i]);
        }

        var font = PdfBundledFonts.GetFontFile(PdfBundledFontFamily.Sans, false, false);
        await using var output = new MemoryStream();
        var written = await new HyperPdfDocumentCreator().Create(new(blocks) { Font = font is null ? null : new(font, 0) }, output)
            .ToTask(CancellationToken.None).ConfigureAwait(false);
        return written.PageCount;
    }

    /// <summary>Opens a generated local fixture.</summary>
    /// <param name="name">The new file name.</param>
    /// <param name="bytes">The generated PDF.</param>
    /// <returns>The open PDF.</returns>
    private IDocument Open(string name, byte[] bytes) => _test.Services.Engine.Open(_test.CreateDocument(name, bytes), null);
}
