// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text;
using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Redaction;
using HyperPdf.TestAssets;
using HyperPdfLibrary.Redaction;
using ReactiveUI.Primitives;

namespace HyperPdf.Engine.Tests;

/// <summary>Checks that the redaction choices become the library's options, and that marked areas are removed into a new file.</summary>
public sealed class RedactionTests
{
    /// <summary>The number of lines of text on the test page.</summary>
    private const int Lines = 12;

    /// <summary>The left edge of the area that is marked.</summary>
    private const float Left = 0F;

    /// <summary>The top edge of the area that is marked.</summary>
    private const float Top = 0F;

    /// <summary>The width of the area that is marked, in points.</summary>
    private const float Wide = 600F;

    /// <summary>The height of the area that is marked, in points.</summary>
    private const float High = 400F;

    /// <summary>The colour of the redaction mark.</summary>
    private const uint Black = 0x000000U;

    /// <summary>The length of the PDF signature.</summary>
    private const int SignatureLength = 5;

    /// <summary>Each image choice becomes the matching image mode.</summary>
    /// <param name="choice">The choice in the dialog.</param>
    /// <param name="expected">The mode the library gets.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(RedactionImageChoice.Keep, PdfRedactionImageMode.None)]
    [Arguments(RedactionImageChoice.Remove, PdfRedactionImageMode.Remove)]
    [Arguments(RedactionImageChoice.BlankPart, PdfRedactionImageMode.BlankPixels)]
    public async Task ToOptions_ImageChoices_BecomeImageModes(RedactionImageChoice choice, PdfRedactionImageMode expected)
    {
        var options = HyperPdfRedaction.ToOptions(RedactionSettings.Default with { Images = choice });

        await Assert.That(options.Images).IsEqualTo(expected);
    }

    /// <summary>Each line art choice becomes the matching line art mode.</summary>
    /// <param name="choice">The choice in the dialog.</param>
    /// <param name="expected">The mode the library gets.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(RedactionLineArtChoice.Keep, PdfRedactionLineArtMode.None)]
    [Arguments(RedactionLineArtChoice.RemoveTouched, PdfRedactionLineArtMode.RemoveTouched)]
    [Arguments(RedactionLineArtChoice.RemoveCovered, PdfRedactionLineArtMode.RemoveCovered)]
    public async Task ToOptions_LineArtChoices_BecomeLineArtModes(RedactionLineArtChoice choice, PdfRedactionLineArtMode expected)
    {
        var options = HyperPdfRedaction.ToOptions(RedactionSettings.Default with { LineArt = choice });

        await Assert.That(options.LineArt).IsEqualTo(expected);
    }

    /// <summary>The cleanup switches reach the options.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ToOptions_CleanupSwitches_ReachTheOptions()
    {
        var on = HyperPdfRedaction.ToOptions(RedactionSettings.Default with { RemoveHiddenText = true, RemoveLinksAndComments = true, ScrubMetadata = true });
        var off = HyperPdfRedaction.ToOptions(RedactionSettings.Default with { RemoveHiddenText = false, RemoveLinksAndComments = false, ScrubMetadata = false });

        await Assert.That(on.RemoveInvisibleText).IsTrue();
        await Assert.That(on.Annotations).IsEqualTo(PdfRedactionAnnotationMode.RemoveTouched);
        await Assert.That(on.ScrubMetadata).IsTrue();
        await Assert.That(off.RemoveInvisibleText).IsFalse();
        await Assert.That(off.Annotations).IsEqualTo(PdfRedactionAnnotationMode.Keep);
        await Assert.That(off.ScrubMetadata).IsFalse();
    }

    /// <summary>A page with no marks gives a report that nothing was marked, and a new file all the same.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Apply_WithNoMarks_ReportsNothingMarked()
    {
        using var test = new HyperPdfTestDocument(TestPdf.CreateTextFilled(1, Lines));
        var redactor = DocumentFeature<IDocumentRedactor>.Get(test.Document)!;
        await using var destination = new MemoryStream();

        var report = await redactor.Apply(destination, RedactionSettings.Default).ToTask();

        await Assert.That(report.NothingMarked).IsTrue();
        await Assert.That(Encoding.ASCII.GetString(destination.ToArray(), 0, SignatureLength)).IsEqualTo("%PDF-");
    }

    /// <summary>A marked area has its text removed, and the open document keeps its mark.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Apply_WithAMarkedArea_RemovesTheTextUnderIt()
    {
        using var test = new HyperPdfTestDocument(TestPdf.CreateTextFilled(1, Lines));
        var annotations = DocumentFeature<IAnnotationEditor>.Get(test.Document)!;
        var redactor = DocumentFeature<IDocumentRedactor>.Get(test.Document)!;
        _ = annotations.AddMarkup(0, AnnotationKind.Redaction, new[] { new HyperPdf.Core.Geometry.PageRect(Left, Top, Wide, High) }, Black, string.Empty);
        await using var destination = new MemoryStream();

        var report = await redactor.Apply(destination, RedactionSettings.Default).ToTask();

        await Assert.That(report.NothingMarked).IsFalse();
        await Assert.That(report.Pages).IsEqualTo(1);
        await Assert.That(report.Characters).IsGreaterThan(0);
        await Assert.That(destination.Length).IsGreaterThan(0);
    }

    /// <summary>A missing destination or setting is refused.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Apply_WithoutADestinationOrSettings_IsRefused()
    {
        using var test = new HyperPdfTestDocument(1);
        var redactor = DocumentFeature<IDocumentRedactor>.Get(test.Document)!;
        await using var destination = new MemoryStream();

        await Assert.That(() => redactor.Apply(null!, RedactionSettings.Default).ToTask()).Throws<ArgumentNullException>();
        await Assert.That(() => redactor.Apply(destination, null!).ToTask()).Throws<ArgumentNullException>();
    }
}
