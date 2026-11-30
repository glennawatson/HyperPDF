// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Forms;
using HyperPdf.Core.Ocr;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels.Finding;
using HyperPdf.ViewModels.Output;
using HyperPdf.ViewModels.Preferences;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks local file and page workflows with a real PDF engine.</summary>
public sealed class OfflineDocumentToolsTests
{
    /// <summary>A word in the test documents.</summary>
    private const string SearchWord = "quick";

    /// <summary>Checks an index is discarded after the source file changes.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task FolderIndexReadsOnlyCurrentFiles(CancellationToken token)
    {
        using var test = new TestServices();
        var source = test.CreateDocument("index.pdf", 1);
        var index = Path.Combine(test.Directory, "index");

        var saved = await FolderTextIndex.BuildAsync(test.Services.Engine, index, source, token);
        var current = await FolderTextIndex.ReadAsync(index, source, token);
        await File.AppendAllTextAsync(source, "\n", token);
        var changed = await FolderTextIndex.ReadAsync(index, source, token);

        await Assert.That(saved).IsTrue();
        await Assert.That(current?.Single()).Contains(SearchWord);
        await Assert.That(changed).IsNull();
    }

    /// <summary>Checks a saved action creates a new PDF without replacing an earlier run or the source.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task BatchActionLeavesSourceAndExistingOutputAlone(CancellationToken token)
    {
        using var test = new TestServices();
        var source = test.CreateDocument("batch.pdf", 1);
        var recipe = new BatchActionRecipe(BatchActionRecipe.CurrentVersion, true, false, false, false);
        var before = await File.ReadAllBytesAsync(source, token);

        var first = await BatchActions.ProcessAsync(test.Services.Engine, source, test.Directory, recipe, token);
        var output = Path.Combine(test.Directory, "batch-processed.pdf");
        var saved = await File.ReadAllBytesAsync(output, token);
        var second = await BatchActions.ProcessAsync(test.Services.Engine, source, test.Directory, recipe, token);

        await Assert.That(first).IsNull();
        await Assert.That(second).IsNotNull();
        await Assert.That((await File.ReadAllBytesAsync(output, token)).AsSpan().SequenceEqual(saved)).IsTrue();
        await Assert.That((await File.ReadAllBytesAsync(source, token)).AsSpan().SequenceEqual(before)).IsTrue();
    }

    /// <summary>Saves copied text as a searchable PDF through the clipboard command.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task ClipboardTextCreatesANewSearchablePdf(CancellationToken token)
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        var path = Path.Combine(test.Directory, "clipboard.pdf");
        using var text = main.ClipboardTextInteraction.RegisterHandler(static context => context.SetOutput("Copied heading\nA second line"));
        using var destination = main.ConvertDestinationInteraction.RegisterHandler(context => context.SetOutput(path));

        _ = await main.CreatePdfFromClipboardTextCommand.Execute().ToTask(token);
        using var created = await test.Services.Engine.Load(path, null).ToTask(token);
        var content = created.GetText(0, 0, created.GetCharacterCount(0));

        await Assert.That(content).Contains("Copied heading");
        await Assert.That(content).Contains("A second line");
    }

    /// <summary>Checks pale scan marks are cleaned without changing the input or dark text.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task ScanCleanupLightensPaperAndKeepsInk(CancellationToken token)
    {
        const byte Paper = 230;
        const byte Ink = 80;
        const int Width = 2;
        const int PaperChannel = 6;
        byte[] pixels = [Ink, Ink, Ink, byte.MaxValue, Paper, Paper, Paper, byte.MaxValue];

        var cleaned = ScanImageCleanup.Apply(new(pixels, Width, 1), 0F, true, token);

        await Assert.That(cleaned.Pixels.Span[0]).IsEqualTo(Ink);
        await Assert.That(cleaned.Pixels.Span[PaperChannel]).IsEqualTo(byte.MaxValue);
        await Assert.That(pixels[PaperChannel]).IsEqualTo(Paper);
    }

    /// <summary>Checks a correction stays associated with its original word when switching review lists.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task OcrReviewRetainsCorrectionsAcrossReviewLists(CancellationToken token)
    {
        const float High = 99;
        const float Low = 25;
        const int Inset = 5;
        const int WordWidth = 12;
        const int WordHeight = 10;
        const int SecondLeft = 25;
        using var test = new TestServices();
        var path = test.CreateDocument("words.pdf", 1);
        using var document = await test.Services.Engine.Load(path, null).ToTask(token);
        List<OcrWord> words = [new("Good", new(Inset, Inset, WordWidth, WordHeight), High), new("W0rd", new(SecondLeft, Inset, WordWidth, WordHeight), Low)];
        using var review = new OcrReviewViewModel(document, 0, words);

        review.SetText("Word");
        review.SetShowAll(true);
        review.Move(1);

        await Assert.That(review.Corrected).IsEqualTo("Word");
        await Assert.That(review.CorrectedWords().Select(static word => word.Text).ToArray()).IsEquivalentTo(["Good", "Word"]);
    }

    /// <summary>Checks the numbered reading order points to editable PDF tag ids.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task ReadingRegionsPointToExistingTags(CancellationToken token)
    {
        using var test = new TestServices();
        var path = test.CreateDocument("tagged.pdf", TestPdf.CreateTagged());
        using var document = await test.Services.Engine.Load(path, null).ToTask(token);
        var editor = DocumentFeature<ITagEditor>.Get(document)!;
        var regions = await editor.ReadRegions(0).ToTask(token);
        var tags = editor.GetTags();

        await Assert.That(regions).IsNotEmpty();
        await Assert.That(Array.TrueForAll(regions, region => tags.Exists(tag => tag.Id == region.TagId))).IsTrue();
    }

    /// <summary>Checks a printed form can become fillable through the review command.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task CreatesOnlyApprovedDetectedFields(CancellationToken token)
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("printed.pdf", TestPdf.CreateFlatForm())]);
        var tab = main.SelectedTab!;
        var design = tab.FormDesign;
        using var review = design.ReviewDetectedFieldsInteraction.RegisterHandler(static context =>
        {
            context.Input.SetSelected(0, true);
            context.SetOutput(true);
        });

        _ = await design.DetectFieldsCommand.Execute().ToTask(token);
        var editor = DocumentFeature<IFormDesigner>.Get(tab.TryGetDocument())!;
        var fields = await editor.GetFields().ToTask(token);

        await Assert.That(fields.Length).IsEqualTo(1);
        await Assert.That(fields[0].Kind).IsEqualTo(FormFieldKind.Text);
    }

    /// <summary>Marks one search hit while preserving the underlying page text until Apply Redactions.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task SearchRedactionsMarkOnlyTheChosenHit(CancellationToken token)
    {
        const int Pages = 2;
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("search.pdf", Pages)]);
        var tab = main.SelectedTab!;
        var search = tab.Search;
        search.Open();
        search.Query = SearchWord;
        _ = await TestWait.UntilAsync(() => search.Results.Count >= Pages && !search.IsSearching);
        using var review = search.RedactionMatchesInteraction.RegisterHandler(static context =>
        {
            context.Input.SetSelected(0, true);
            context.SetOutput(true);
        });

        _ = await search.MarkSearchMatchesCommand.Execute().ToTask(token);
        var document = tab.TryGetDocument()!;
        var editor = DocumentFeature<IAnnotationEditor>.Get(document)!;
        var marks = new List<PageAnnotation>();
        editor.GetAnnotations(0, marks);
        editor.GetAnnotations(1, marks);

        await Assert.That(marks.Count(static mark => mark.Kind == AnnotationKind.Redaction)).IsEqualTo(1);
        await Assert.That(document.GetText(0, 0, document.GetCharacterCount(0))).Contains(SearchWord);
    }

    /// <summary>Checks the grid moves the leading corner to a page-space intersection.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task GuideGridUsesPageCoordinates()
    {
        const float Left = 15F;
        const float Top = 23F;
        const float Width = 50F;
        const float Height = 45F;
        const float BeforeNextGridLine = 40F;
        const float NearTwoGridLines = 70F;
        const float OneGridLine = 36F;
        const float TwoGridLines = OneGridLine * 2;
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("grid.pdf", 1)]);
        var guides = main.SelectedTab!.Guides;

        var snapped = guides.Snap(new(Left, Top, Width, Height), new(BeforeNextGridLine - Left, NearTwoGridLines - Top));

        await Assert.That(snapped).IsEqualTo(new(OneGridLine - Left, TwoGridLines - Top));
    }
}
