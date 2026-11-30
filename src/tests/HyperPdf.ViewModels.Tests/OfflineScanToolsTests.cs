// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Ocr;
using HyperPdf.ViewModels.Output;
using HyperPdf.ViewModels.Preferences;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks local file and page workflows with a real PDF engine.</summary>
public sealed class OfflineScanToolsTests
{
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
