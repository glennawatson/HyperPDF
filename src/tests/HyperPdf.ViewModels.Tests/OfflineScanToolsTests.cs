// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Ocr;
using HyperPdf.ViewModels.Output;
using HyperPdf.ViewModels.Preferences;
using HyperPdfLibrary.Creation;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.Objects;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks local file and page workflows with a real PDF engine.</summary>
public sealed class OfflineScanToolsTests
{
    /// <summary>Writes the selected resolution and compression to the saved PDF.</summary>
    /// <param name="sharp">Whether to keep text detail.</param>
    /// <param name="expectedPixels">The output width and height in pixels.</param>
    /// <param name="filter">The image's compression filter.</param>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(true, 300, KnownName.FlateDecode)]
    [Arguments(false, 144, KnownName.DCTDecode)]
    public async Task CleanupSavesTheSelectedImageQuality(bool sharp, int expectedPixels, KnownName filter, CancellationToken token)
    {
        const int PointsPerInch = 72;
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        var source = new PdfDocumentCreator(new());
        var sample = source.AddRaster(new(PdfRasterFormat.Gray8, 1, 1, new byte[1]), PdfImageOptions.Default, token);
        using (var page = source.BeginPage(PointsPerInch, PointsPerInch))
        {
            page.DrawImage(sample, 0, 0, PointsPerInch, PointsPerInch);
            _ = page.Finish();
        }

        await using var bytes = new MemoryStream();
        _ = await source.SaveAsync(bytes, token);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("scan.pdf", bytes.ToArray())]);
        var tab = main.SelectedTab!;
        var output = Path.Combine(test.Directory, "cleaned.pdf");
        using var review = tab.ScanCleanupInteraction.RegisterHandler(context =>
        {
            context.Input.KeepTextSharp = sharp;
            context.SetOutput(true);
        });
        using var save = tab.ExportInteraction.RegisterHandler(context => context.SetOutput(output));

        _ = await tab.CleanScannedPageCommand.Execute().ToTask(token);

        using var result = PdfDocumentReader.Open(await File.ReadAllBytesAsync(output, token), null);
        var images = PdfDocumentPages.GetPage(result, 0).Resources!.GetDictionary(KnownName.XObject)!;
        var image = images.GetStream(images.GetKeyAt(0))!.Dictionary;
        await Assert.That(result.PageCount).IsEqualTo(1);
        await Assert.That(image.GetInt32(KnownName.Width)).IsEqualTo(expectedPixels);
        await Assert.That(image.GetInt32(KnownName.Height)).IsEqualTo(expectedPixels);
        await Assert.That(image.IsName(KnownName.Filter, filter)).IsTrue();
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
}
