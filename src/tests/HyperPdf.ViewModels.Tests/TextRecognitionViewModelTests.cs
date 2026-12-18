// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.ViewModels;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Tests for <see cref="TextRecognitionViewModel"/>.</summary>
public sealed class TextRecognitionViewModelTests
{
    /// <summary>The pages in the text document.</summary>
    private const int TextPages = 2;

    /// <summary>Verifies recognising a scanned tab gives it text, marks it unsaved and says what happened.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task RecognisesScannedTab()
    {
        using var test = new TestServices();
        RecognitionSamples.RequireEngine(test);
        var path = Path.Combine(test.Directory, "scan.pdf");
        await File.WriteAllBytesAsync(path, RecognitionSamples.CreateScan(test.CreateDocument("source.pdf", 1)));
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [path]);
        var tab = main.SelectedTab!;
        var before = tab.TryGetDocument()!.GetCharacterCount(0);

        _ = await tab.TextRecognition.RecognizeCommand.Execute().ToTask();

        await Assert.That(before).IsEqualTo(0);
        await Assert.That(tab.TryGetDocument()!.GetCharacterCount(0)).IsGreaterThan(0);
        await Assert.That(tab.HasUnsavedChanges).IsTrue();
        await Assert.That(tab.Notice).IsEqualTo(TextRecognitionViewModel.Describe(1, 0, 1, false));
        await Assert.That(tab.TextRecognition.IsRunning).IsFalse();
    }

    /// <summary>
    /// Verifies a fresh profile, with nothing downloaded, recognises English with the managed recogniser and the English
    /// data shipped in the app's own folder.
    /// </summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task FreshProfileRecognisesEnglishWithShippedData()
    {
        using var test = new TestServices();
        RecognitionSamples.RequireEngine(test);
        var packs = test.Services.Ocr.LanguageDirectory;
        var path = Path.Combine(test.Directory, "fresh.pdf");
        await File.WriteAllBytesAsync(path, RecognitionSamples.CreateScan(test.CreateDocument("fresh-source.pdf", 1)));
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [path]);
        var tab = main.SelectedTab!;

        _ = await tab.TextRecognition.RecognizeCommand.Execute().ToTask();

        await Assert.That(test.Services.Ocr.BundledLanguageDirectory).IsEqualTo(Path.Combine(AppContext.BaseDirectory, "tessdata"));
        await Assert.That(Directory.Exists(packs) ? Directory.GetFiles(packs) : []).IsEmpty();
        await Assert.That(tab.TextRecognition.IsLanguageBarOpen).IsFalse();
        await Assert.That(tab.TryGetDocument()!.GetCharacterCount(0)).IsGreaterThan(0);
        await Assert.That(tab.Notice).IsEqualTo(TextRecognitionViewModel.Describe(1, 0, 1, false));
    }

    /// <summary>Verifies a document that already has text is left alone, with a plain explanation.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task LeavesTextDocumentAlone()
    {
        using var test = new TestServices();
        RecognitionSamples.RequireEngine(test);
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("text.pdf", TextPages)]);
        var tab = main.SelectedTab!;

        _ = await tab.TextRecognition.RecognizeCommand.Execute().ToTask();

        await Assert.That(tab.HasUnsavedChanges).IsFalse();
        await Assert.That(tab.Notice).IsEqualTo("Every page already has text, so there was nothing to recognise.");
    }

    /// <summary>Verifies the outcome messages.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task DescribesOutcome()
    {
        await Assert.That(TextRecognitionViewModel.Describe(1, 0, 1, false)).StartsWith("Text recognised on 1 page.");
        await Assert.That(TextRecognitionViewModel.Describe(TextPages, 0, TextPages, true)).StartsWith("Stopped. Text recognised on 2 pages.");
        await Assert.That(TextRecognitionViewModel.Describe(0, 1, TextPages, false)).IsEqualTo("No text was found on the scanned pages.");
    }
}
