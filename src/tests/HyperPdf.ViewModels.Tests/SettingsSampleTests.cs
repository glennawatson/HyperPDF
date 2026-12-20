// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Forms;
using HyperPdf.Core.Rendering;
using HyperPdf.Engine;
using HyperPdf.ViewModels.Preferences;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks that the sample pages draw again only what a choice changes.</summary>
public sealed class SettingsSampleTests
{
    /// <summary>Settings as a new install has them.</summary>
    private static readonly SettingsLook Plain = new(RenderSharpness.Default, RenderSharpness.Default, FormHighlight.Default, PageTone.None);

    /// <summary>Verifies that a colour redraws only the page of colours, and a sharpness choice only the samples tried.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Draw_KeepsThePicturesAChoiceDoesNotTouch(CancellationToken cancellationToken)
    {
        using var sample = new SettingsSample(new HyperPdfEngine());
        var sharp = RenderSharpness.Default with { TextEdges = TextEdgeChoice.Sharp };

        var first = sample.Draw(Plain, cancellationToken)!;
        var toned = sample.Draw(Plain with { Tone = new(0xFF1D2B3A, 0xFFF5E6C8) }, cancellationToken)!;
        var tried = sample.Draw(Plain with { Chosen = sharp }, cancellationToken)!;
        var applied = sample.Draw(Plain with { Now = sharp, Chosen = sharp }, cancellationToken)!;

        await Assert.That(toned.Text).IsEqualTo(first.Text);
        await Assert.That(toned.Page.Pixels.Equals(first.Page.Pixels)).IsFalse();
        await Assert.That(tried.Text.Now).IsEqualTo(first.Text.Now);
        await Assert.That(tried.Text.Chosen.Pixels.Span.SequenceEqual(first.Text.Chosen.Pixels.Span)).IsFalse();
        await Assert.That(applied.Page).IsEqualTo(tried.Page);
        await Assert.That(applied.Text.Now.Pixels.Span.SequenceEqual(tried.Text.Chosen.Pixels.Span)).IsTrue();
    }

    /// <summary>Verifies that going back to settings drawn before draws the same pixels, so nothing of another drawing is left in a picture.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Draw_LeavesNothingOfTheDrawingBefore(CancellationToken cancellationToken)
    {
        using var sample = new SettingsSample(new HyperPdfEngine());
        var sharp = RenderSharpness.Default with { TextEdges = TextEdgeChoice.Sharp };

        var before = sample.Draw(Plain, cancellationToken)!;
        _ = sample.Draw(Plain with { Now = sharp, Chosen = sharp }, cancellationToken);
        var after = sample.Draw(Plain, cancellationToken)!;

        foreach (var shown in Enum.GetValues<SharpnessDemonstration>().Where(static shown => shown != SharpnessDemonstration.Any))
        {
            await Assert.That(after.Of(shown).Now.Pixels.Span.SequenceEqual(before.Of(shown).Now.Pixels.Span)).IsTrue();
        }

        await Assert.That(after.Page.Pixels.Span.SequenceEqual(before.Page.Pixels.Span)).IsTrue();
    }

    /// <summary>Verifies that nothing is drawn once the window has closed, and a drawing replaced by a newer one stops.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Draw_StopsWhenClosedOrReplaced()
    {
        var sample = new SettingsSample(new HyperPdfEngine());
        await Assert.That(() => sample.Draw(Plain, new(true))).Throws<OperationCanceledException>();
        sample.Dispose();

        await Assert.That(sample.Draw(Plain, CancellationToken.None)).IsNull();
    }
}
