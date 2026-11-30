// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using BenchmarkDotNet.Attributes;
using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Forms;
using HyperPdf.Core.Forms.Detection;
using HyperPdf.Core.Geometry;
using HyperPdf.Core.Search;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels;
using HyperPdf.ViewModels.Finding;
using HyperPdf.ViewModels.FormFilling;
using HyperPdf.ViewModels.Output;
using HyperPdf.ViewModels.Preferences;
using HyperPdf.ViewModels.Tests;
using HyperPdf.ViewModels.Viewing;
using HyperPdfLibrary.Interchange;
using ReactiveUI.Primitives;

namespace HyperPdf.Benchmarks;

/// <summary>Measures the local document, review and print workflows.</summary>
public class OfflineDocumentToolsBenchmarks
{
    /// <summary>The number of pages to split.</summary>
    private const int PageCount = 8;

    /// <summary>The number of pages in each split part.</summary>
    private const int PartSize = 2;

    /// <summary>The number of sides of the uncompressed scan.</summary>
    private const int ScanSide = 256;

    /// <summary>The word used by the search benchmarks.</summary>
    private const string SearchWord = "quick";

    /// <summary>The coverage limit used for the print proof.</summary>
    private const int InkLimit = 200;

    /// <summary>The word's character count in the redaction fixture.</summary>
    private const int MatchLength = 4;

    /// <summary>The confidence supplied by the recogniser for the misspelt word.</summary>
    private const float Confidence = 22F;

    /// <summary>The new widget on the form.</summary>
    private static readonly PageRect FieldBounds = new(100, 200, 100, 20);

    /// <summary>The recognised word and its location on the page.</summary>
    private static readonly PageRect WordBounds = new(10, 10, 20, 15);

    /// <summary>The match rectangle on each page.</summary>
    private static readonly PageRect RedactionBounds = new(10, 10, 20, 10);

    /// <summary>Where the moved object starts.</summary>
    private static readonly PageRect GridObject = new(17F, 15F, 20F, 10F);

    /// <summary>How far the object is dragged before snapping.</summary>
    private static readonly PagePoint GridDrag = new(36F, 40F);

    /// <summary>The BMP page used as input for the scan cleanup.</summary>
    private PageImageSource _scanImage;

    /// <summary>The settings and files created for the run.</summary>
    private TestServices _test = null!;

    /// <summary>The window state that owns the page guides.</summary>
    private MainViewModel _main = null!;

    /// <summary>The many-page source for read operations.</summary>
    private IDocument _source = null!;

    /// <summary>The document with editable tagged regions.</summary>
    private IDocument _tagged = null!;

    /// <summary>The document with CMYK process ink.</summary>
    private IDocument _ink = null!;

    /// <summary>The form printed as drawing instructions.</summary>
    private IDocument _flat = null!;

    /// <summary>The document with editable text fields.</summary>
    private IDocument _form = null!;

    /// <summary>The document with embedded images.</summary>
    private IDocument _scan = null!;

    /// <summary>The document with a review comment.</summary>
    private IDocument _comments = null!;

    /// <summary>The native clipboard text as received by the creation tool.</summary>
    private string _clipboard = string.Empty;

    /// <summary>The local source file reused by the file operations.</summary>
    private string _path = string.Empty;

    /// <summary>The saved index made before measuring repeated lookups.</summary>
    private string _index = string.Empty;

    /// <summary>The output folder used for a single benchmark operation.</summary>
    private string _output = string.Empty;

    /// <summary>The responses brought together by the CSV tool.</summary>
    private string[] _responses = [];

    /// <summary>The names of the previewed inks.</summary>
    private string[] _inks = [];

    /// <summary>Creates the local inputs outside the measurement.</summary>
    /// <returns>A task.</returns>
    [GlobalSetup]
    public async Task Setup()
    {
        _test = new();
        _main = new(_test.Services);
        _path = _test.CreateDocument("source.pdf", PageCount);
        _source = _test.Services.Engine.Open(_path, null);
        _tagged = Open("tagged.pdf", TestPdf.CreateTagged());
        _ink = Open("ink.pdf", TestPdf.CreateInkProofPage());
        _flat = Open("flat.pdf", TestPdf.CreateFlatForm());
        _comments = Open("comments.pdf", TestPdf.CreateWithFreeText());
        _form = Open("form.pdf", TestPdf.CreateForm());
        _scan = Open("scan.pdf", TestPdf.CreateScan(new byte[ScanSide * ScanSide], ScanSide, ScanSide));
        _scanImage = ScanImageCleanup.Capture(_scan, 0, ScanSide, CancellationToken.None);
        _inks = await DocumentFeature<IPageInkPreview>.Get(_ink)!.ReadInksAsync(0, CancellationToken.None).ConfigureAwait(false);
        var designer = DocumentFeature<IFormDesigner>.Get(_form)!;
        _ = await designer.CreateField(new(FormFieldKind.Text, "BenchmarkField", [new(0, FieldBounds)])).ToTask(CancellationToken.None).ConfigureAwait(false);

        _clipboard = string.Join('\n', Enumerable.Repeat("The quick brown fox jumps over the lazy dog.", PageCount));
        _index = Path.Combine(_test.Directory, "index");
        _output = Path.Combine(_test.Directory, "output");
        _ = Directory.CreateDirectory(_output);
        _ = await FolderTextIndex.BuildAsync(_test.Services.Engine, _index, _path, CancellationToken.None).ConfigureAwait(false);
        _responses = [Path.Combine(_test.Directory, "answer.fdf"), Path.Combine(_test.Directory, "answer.xfdf")];
        var response = new PdfInterchangeData();
        response.Fields.Add(new("Name", ["Ada"]));
        await File.WriteAllBytesAsync(_responses[0], FdfWriter.Write(response), CancellationToken.None).ConfigureAwait(false);
        await File.WriteAllBytesAsync(_responses[1], XfdfWriter.Write(response), CancellationToken.None).ConfigureAwait(false);
        await TestServices.OpenAndWaitAsync(_main, [_path]).ConfigureAwait(false);
    }

    /// <summary>Closes the documents and removes their generated files.</summary>
    [GlobalCleanup]
    public void Cleanup()
    {
        _main.Dispose();
        _source.Dispose();
        _tagged.Dispose();
        _ink.Dispose();
        _flat.Dispose();
        _form.Dispose();
        _scan.Dispose();
        _comments.Dispose();
        _test.Dispose();
    }

    /// <summary>Finds the editable regions behind the reading order overlay.</summary>
    /// <returns>The page's tagged regions.</returns>
    [Benchmark]
    public Task<TagReadingRegion[]> ReadVisualOrder() => DocumentFeature<ITagEditor>.Get(_tagged)!.ReadRegions(0).ToTask(CancellationToken.None);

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

    /// <summary>Finds candidate widgets on a printed form.</summary>
    /// <returns>The number of fields found.</returns>
    [Benchmark]
    public int DetectFormFields()
    {
        var regions = new List<FormRegion>();
        new FlatFormFinder().Find(_flat, 0, regions, CancellationToken.None);
        return regions.Count;
    }

    /// <summary>Moves the last form field before the other fields.</summary>
    /// <returns>The result of the document edit.</returns>
    [Benchmark]
    public Task<DocumentEditResult> ChangeFormTabOrder()
    {
        var order = DocumentFeature<IFormOrder>.Get(_form)!;
        var widgets = new List<int>();
        order.GetTabOrder(0, widgets);
        widgets.Reverse();
        return order.SetTabOrder(0, [.. widgets]).ToTask(CancellationToken.None);
    }

    /// <summary>Writes two local answers to the same CSV.</summary>
    /// <returns>The bytes written.</returns>
    [Benchmark]
    public async Task<long> CombineFormResponses()
    {
        await using var csv = new MemoryStream();
        _ = await FormResponsesCsv.WriteAsync(csv, _responses, CancellationToken.None).ConfigureAwait(false);
        return csv.Length;
    }

    /// <summary>Saves two-page parts of the source PDF.</summary>
    /// <returns>The part count.</returns>
    [Benchmark]
    public async Task<int> SplitPdfIntoParts()
    {
        var manager = DocumentFeature<IPageManagementSource>.Get(_source)!.PageManager;
        var result = await PageManagementViewModel.WriteSplitAsync(manager, _output, "part", PageCount, PartSize, false, CancellationToken.None).ConfigureAwait(false);
        foreach (var path in Directory.EnumerateFiles(_output, "part-*.pdf"))
        {
            File.Delete(path);
        }

        return result.Written;
    }

    /// <summary>Collects page rectangles from the matches selected for redaction.</summary>
    /// <returns>The number of pages with a selected match.</returns>
    [Benchmark]
    public int SelectSearchRedactions()
    {
        List<SearchResultItemViewModel> results = [with(PageCount)];
        for (var page = 0; page < PageCount; page++)
        {
            results.Add(new(page, 0, new(new(page, 0, MatchLength), [RedactionBounds]), "Word"));
        }

        var review = new RedactionMatchesViewModel(results);
        for (var index = 0; index < PageCount; index++)
        {
            review.SetSelected(index, true);
        }

        return review.GetBounds().Count;
    }

    /// <summary>Exports editable comments to an FDF file.</summary>
    /// <returns>The encoded comment data.</returns>
    [Benchmark]
    public byte[] ExportEditableComments() => DocumentFeature<ICommentDataExchange>.Get(_comments)!.Export(CancellationToken.None);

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

    /// <summary>Cleans document metadata with a saved batch recipe.</summary>
    /// <returns>The processing error, when any.</returns>
    [Benchmark]
    public async Task<string?> ProcessBatchRecipe()
    {
        var result = await BatchActions.ProcessAsync(_test.Services.Engine, _path, _output, new(1, true, false, false, false), CancellationToken.None).ConfigureAwait(false);
        File.Delete(Path.Combine(_output, "source-processed.pdf"));
        return result;
    }

    /// <summary>Loads and searches a saved local text index.</summary>
    /// <returns>The number of matches.</returns>
    [Benchmark]
    public async Task<int> SearchFolderIndex()
    {
        var pages = await FolderTextIndex.ReadAsync(_index, _path, CancellationToken.None).ConfigureAwait(false);
        return HyperPdf.Engine.HyperPdfIndexedText.Search(_path, pages!, SearchWord, default, PageCount, CancellationToken.None).Matches.Length;
    }

    /// <summary>Searches the same source PDF directly using the usual folder search path.</summary>
    /// <returns>The number of matches.</returns>
    [Benchmark]
    public async Task<int> SearchFolderWithoutIndex()
    {
        var result = await FolderSearch.Search(_test.Services.Engine, _path, SearchWord, default, PageCount).ToTask(CancellationToken.None).ConfigureAwait(false);
        return result.Matches.Length;
    }

    /// <summary>Finds where an object snaps on the page grid.</summary>
    /// <returns>The snapped drag distance.</returns>
    [Benchmark]
    public PagePoint SnapToPageGrid() => _main.SelectedTab!.Guides.Snap(GridObject, GridDrag);

    /// <summary>Renders the named plates and measures areas over an ink limit.</summary>
    /// <returns>The combined coverage preview.</returns>
    [Benchmark]
    public Task<PageInkProof> PreviewInkCoverage() =>
        DocumentFeature<IPageInkPreview>.Get(_ink)!.ShowAsync(0, _inks, null, InkLimit, CancellationToken.None);

    /// <summary>Opens a generated local fixture.</summary>
    /// <param name="name">The new file name.</param>
    /// <param name="bytes">The generated PDF.</param>
    /// <returns>The open PDF.</returns>
    private IDocument Open(string name, byte[] bytes) => _test.Services.Engine.Open(_test.CreateDocument(name, bytes), null);
}
