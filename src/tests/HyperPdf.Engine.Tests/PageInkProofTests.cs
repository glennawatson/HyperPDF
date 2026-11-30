// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdf.TestAssets;

namespace HyperPdf.Engine.Tests;

/// <summary>Tests declared process tints in the plate preview.</summary>
public sealed class PageInkProofTests
{
    /// <summary>Reads the plate and the combined coverage of a half-page CMYK block.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task KeepsDeclaredTintsAndHighlightsTheLimit(CancellationToken token)
    {
        const int Limit = 200;
        const int HigherLimit = 300;
        const int HighestLimit = 400;
        const int Peak = 250;
        const double HalfArea = 50;
        const double Tolerance = 1;
        using var sample = new HyperPdfTestDocument(TestPdf.CreateInkProofPage());
        var preview = DocumentFeature<IPageInkPreview>.Get(sample.Document)!;

        var inks = await preview.ReadInksAsync(0, token);
        var session = preview.Open(0, inks);
        var cyan = await session.ShowAsync("Cyan", Limit, token);
        var yellow = await session.ShowAsync("Yellow", Limit, token);
        var combined = await session.ShowAsync(null, Limit, token);
        var repeated = await session.ShowAsync(null, Limit, token);
        var higher = await session.ShowAsync(null, HigherLimit, token);
        var highest = await session.ShowAsync(null, HighestLimit, token);

        await Assert.That(inks).IsEquivalentTo(["Cyan", "Magenta", "Yellow", "Black"]);
        await Assert.That(cyan.Image.Pixels.Span[0]).IsEqualTo((byte)0);
        await Assert.That(yellow.Image.Pixels.Span[0]).IsEqualTo(byte.MaxValue);
        await Assert.That(combined.Peak).IsEqualTo(Peak);
        await Assert.That(combined.AreaOverLimit).IsEqualTo(HalfArea).Within(Tolerance);
        await Assert.That(repeated.Image.Pixels.Equals(combined.Image.Pixels)).IsTrue();
        await Assert.That(higher.Image.Pixels.Span[0]).IsLessThan(highest.Image.Pixels.Span[0]);
    }
}
