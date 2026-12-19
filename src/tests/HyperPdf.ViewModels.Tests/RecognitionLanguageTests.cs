// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.TestAssets;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Tests the language bar of text recognition, its downloads, and reviewing a page's words before they are added.</summary>
public sealed class RecognitionLanguageTests
{
    /// <summary>The side of the blank scan, in pixels.</summary>
    private const int Side = 40;

    /// <summary>The language a test picks, which is not shipped.</summary>
    private const string German = "deu";

    /// <summary>The word the fake recogniser reads, corrected by hand.</summary>
    private const string Corrected = "Goodbye";

    /// <summary>A first page that reads poorly changes nothing and asks for the language, and confirming writes the text anyway.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task PoorFirstPageAsksForTheLanguage(CancellationToken token)
    {
        using var pages = await OpenScanAsync(new(new FakeOcr(true) { Confidence = FakeOcr.Poor }));
        var recognition = pages.Tab.TextRecognition;

        _ = await recognition.RecognizeCommand.Execute().ToTask(token);
        var asked = recognition.IsLanguageBarOpen;
        var message = recognition.LanguageBarText;
        var before = pages.Tab.TryGetDocument()!.GetCharacterCount(0);
        _ = await recognition.ConfirmLanguageCommand.Execute().ToTask(token);

        await Assert.That(asked).IsTrue();
        await Assert.That(message).StartsWith("The first scanned page does not read well as English, ");
        await Assert.That(before).IsEqualTo(0);
        await Assert.That(recognition.IsLanguageBarOpen).IsFalse();
        await Assert.That(pages.Tab.TryGetDocument()!.GetCharacterCount(0)).IsGreaterThan(0);
    }

    /// <summary>Picking a language that is not on this computer downloads it and then recognises in it.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task PickedLanguageDownloadsAndRuns(CancellationToken token)
    {
        var ocr = new FakeOcr(true);
        var test = new TestServices(ocr);
        using var pages = await OpenScanAsync(test);
        var recognition = pages.Tab.TextRecognition;

        _ = await recognition.ChooseLanguageCommand.Execute().ToTask(token);
        var opened = recognition.LanguageBarText;
        recognition.LanguageIndex = RecognitionRuns.IndexOf(German);
        var action = recognition.LanguageActionText;
        _ = await recognition.ConfirmLanguageCommand.Execute().ToTask(token);

        await Assert.That(opened).StartsWith("Choose the language of this document.");
        await Assert.That(action).StartsWith("Download German (");
        await Assert.That(ocr.Downloads).IsEqualTo(1);
        await Assert.That(ocr.Created.Single()).IsEqualTo(German);
        await Assert.That(test.Services.Settings.OcrLanguage).IsEqualTo(German);
        await Assert.That(recognition.IsBusy).IsFalse();
    }

    /// <summary>A download that fails says why, and leaves the bar open to try again.</summary>
    /// <param name="kind">The kind of failure.</param>
    /// <param name="said">How the explanation starts.</param>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(DownloadFailure.Stopped, "The download stopped.")]
    [Arguments(DownloadFailure.Offline, "The language could not be downloaded (")]
    [Arguments(DownloadFailure.Damaged, "The language arrived damaged")]
    [Arguments(DownloadFailure.NoRoom, "The language could not be saved: ")]
    public async Task FailedDownloadSaysWhy(DownloadFailure kind, string said, CancellationToken token)
    {
        using var pages = await OpenScanAsync(new(new FakeOcr(true) { DownloadError = ErrorOf(kind) }));
        var recognition = pages.Tab.TextRecognition;

        _ = await recognition.ChooseLanguageCommand.Execute().ToTask(token);
        recognition.LanguageIndex = RecognitionRuns.IndexOf(German);
        _ = await recognition.ConfirmLanguageCommand.Execute().ToTask(token);
        var message = recognition.LanguageBarText;
        var open = recognition.IsLanguageBarOpen;
        _ = await recognition.CloseLanguageBarCommand.Execute().ToTask(token);

        await Assert.That(message).StartsWith(said);
        await Assert.That(open).IsTrue();
        await Assert.That(recognition.IsDownloading).IsFalse();
        await Assert.That(recognition.IsLanguageBarOpen).IsFalse();
    }

    /// <summary>A language setting the app does not know, or one not on this computer, opens the bar before anything runs.</summary>
    /// <param name="setting">The language setting.</param>
    /// <param name="said">How the explanation starts.</param>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments("zzz", "The language set for text recognition is not one the app knows.")]
    [Arguments(German, "This document is set to German, which is not on this computer yet.")]
    public async Task SettingThatCannotRunOpensTheBar(string setting, string said, CancellationToken token)
    {
        var ocr = new FakeOcr(true);
        var test = new TestServices(ocr);
        test.Services.Settings.OcrLanguage = setting;
        using var pages = await OpenScanAsync(test);
        var recognition = pages.Tab.TextRecognition;

        _ = await recognition.RecognizeCommand.Execute().ToTask(token);

        await Assert.That(recognition.IsLanguageBarOpen).IsTrue();
        await Assert.That(recognition.LanguageBarText).StartsWith(said);
        await Assert.That(ocr.Created).IsEmpty();
    }

    /// <summary>A recogniser that cannot start says so and leaves the pages alone.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task MissingRecogniserSaysSo(CancellationToken token)
    {
        using var pages = await OpenScanAsync(new(new FakeOcr(false)));

        _ = await pages.Tab.TextRecognition.RecognizeCommand.Execute().ToTask(token);

        await Assert.That(pages.Tab.Notice).IsEqualTo(OcrSetup.EngineUnavailableText);
        await Assert.That(pages.Tab.TextRecognition.IsLanguageBarOpen).IsFalse();
    }

    /// <summary>Stop ends the run after the page being read, and puts the controls back.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task StopEndsTheRun(CancellationToken token)
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ocr = new FakeOcr(true) { Gate = gate };
        using var pages = await OpenScanAsync(new(ocr));
        var recognition = pages.Tab.TextRecognition;

        using (recognition.RecognizeCommand.Execute().Subscribe(static _ => { }))
        {
            await ocr.Reached.Task.WaitAsync(token);
            _ = await recognition.StopCommand.Execute().ToTask(token);
            gate.SetResult();
            _ = await TestWait.UntilAsync(() => !recognition.IsRunning);
        }

        await Assert.That(pages.Tab.Notice).StartsWith("Stopped. ");
        await Assert.That(recognition.IsBusy).IsFalse();
        await Assert.That(recognition.ProgressText).IsEmpty();
    }

    /// <summary>The words read on a page can be corrected before they are added; closing the review adds nothing.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task ReviewedWordsAreAdded(CancellationToken token)
    {
        using var pages = await OpenScanAsync(new(new FakeOcr(true)));
        var recognition = pages.Tab.TextRecognition;
        var keep = false;
        using var window = recognition.CorrectWordsInteraction.RegisterHandler(context =>
        {
            context.Input.SetText(Corrected);
            context.SetOutput(keep);
        });

        _ = await recognition.ReviewPageTextCommand.Execute().ToTask(token);
        var closed = pages.Tab.TryGetDocument()!.GetCharacterCount(0);
        keep = true;
        _ = await recognition.ReviewPageTextCommand.Execute().ToTask(token);

        await Assert.That(closed).IsEqualTo(0);
        await Assert.That(pages.Tab.TryGetDocument()!.GetCharacterCount(0)).IsEqualTo(Corrected.Length);
        await Assert.That(pages.Tab.Notice).IsEqualTo("Added the reviewed text. Save the PDF to keep it.");
    }

    /// <summary>A page that has text already has nothing to review.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task PageWithTextHasNothingToReview(CancellationToken token)
    {
        using var pages = await OpenPages.OpenAsync(TestPdf.Create(1), new(new FakeOcr(true)));

        _ = await pages.Tab.TextRecognition.ReviewPageTextCommand.Execute().ToTask(token);

        await Assert.That(pages.Tab.Notice).StartsWith("This page already contains searchable text.");
    }

    /// <summary>The page changing while its words are reviewed keeps the words out of it.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task ChangedPageRefusesTheReviewedWords(CancellationToken token)
    {
        using var pages = await OpenScanAsync(new(new FakeOcr(true)));
        var tab = pages.Tab;
        using var window = tab.TextRecognition.CorrectWordsInteraction.RegisterHandler(context =>
        {
            tab.ReportPageChange(0);
            context.SetOutput(true);
        });

        _ = await tab.TextRecognition.ReviewPageTextCommand.Execute().ToTask(token);

        await Assert.That(tab.Notice).StartsWith("The page changed.");
    }

    /// <summary>The languages window opens from the menu and its list goes with it.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task ManagesTheLanguages(CancellationToken token)
    {
        using var pages = await OpenScanAsync(new(new FakeOcr(true)));
        var opened = 0;
        using var window = pages.Tab.TextRecognition.ManageLanguagesInteraction.RegisterHandler(context =>
        {
            opened++;
            context.SetOutput(true);
        });

        _ = await pages.Tab.TextRecognition.ManageLanguagesCommand.Execute().ToTask(token);

        await Assert.That(opened).IsEqualTo(1);
    }

    /// <summary>Opens a blank scanned page.</summary>
    /// <param name="test">The services.</param>
    /// <returns>The open document.</returns>
    private static Task<OpenPages> OpenScanAsync(TestServices test) => OpenPages.OpenAsync(TestPdf.CreateScan(new byte[Side * Side], Side, Side), test);

    /// <summary>Makes the error of a failed download.</summary>
    /// <param name="kind">The kind of failure.</param>
    /// <returns>The error.</returns>
    private static Exception ErrorOf(DownloadFailure kind) => kind switch
    {
        DownloadFailure.Stopped => new OperationCanceledException(),
        DownloadFailure.Offline => new HttpRequestException("No connection"),
        DownloadFailure.Damaged => new InvalidDataException(),
        _ => new IOException("No room"),
    };
}
