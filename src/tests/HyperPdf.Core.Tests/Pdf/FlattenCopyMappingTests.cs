// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Flattening;
using HyperPdf.Engine;
using HyperPdfLibrary.Document;

namespace HyperPdf.Core.Tests.Pdf;

/// <summary>Checks how a flattened copy's options and the library's report become the notes a reader sees.</summary>
public sealed class FlattenCopyMappingTests
{
    /// <summary>The subtype of the annotations the reports skip.</summary>
    private const string Subtype = "Stamp";

    /// <summary>The pages the finished report changed.</summary>
    private const int PagesChanged = 3;

    /// <summary>The annotations the finished report drew.</summary>
    private const int AnnotationsDrawn = 4;

    /// <summary>The widgets the finished report drew.</summary>
    private const int WidgetsDrawn = 5;

    /// <summary>The pages the finished report turned upright.</summary>
    private const int RotationsBaked = 2;

    /// <summary>Verifies that each part of the document to flatten becomes the library's matching targets.</summary>
    /// <param name="scope">The scope the reader chose.</param>
    /// <param name="targets">The targets the library is given.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(FlattenCopyScope.FormFields, PdfFlattenTargets.WidgetsOnly)]
    [Arguments(FlattenCopyScope.CommentsAndMarkup, PdfFlattenTargets.MarkupOnly)]
    [Arguments(FlattenCopyScope.Everything, PdfFlattenTargets.All)]
    [Arguments(FlattenCopyScope.EverythingButLinks, PdfFlattenTargets.WithoutLinks)]
    public async Task ToLibrary_Scope_ChoosesTheMatchingTargets(FlattenCopyScope scope, PdfFlattenTargets targets) =>
        await Assert.That(HyperPdfFlattenCopyMapping.ToLibrary(new(scope, FlattenCopyLook.Screen, false)).Targets).IsEqualTo(targets);

    /// <summary>Verifies that the look and the upright choice carry over.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ToLibrary_LookAndUpright_CarryOver()
    {
        var print = HyperPdfFlattenCopyMapping.ToLibrary(new(FlattenCopyScope.Everything, FlattenCopyLook.Print, true));
        var screen = HyperPdfFlattenCopyMapping.ToLibrary(new(FlattenCopyScope.Everything, FlattenCopyLook.Screen, false));

        await Assert.That(print.Mode).IsEqualTo(PdfFlattenMode.Print);
        await Assert.That(print.BakeRotation).IsTrue();
        await Assert.That(screen.Mode).IsEqualTo(PdfFlattenMode.Display);
        await Assert.That(screen.BakeRotation).IsFalse();
    }

    /// <summary>Verifies that a signed document is refused with the clause that explains why, and nothing is counted.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Signed_Document_IsRefused()
    {
        var result = HyperPdfFlattenCopyMapping.Signed();

        await Assert.That(result.Flattened).IsFalse();
        await Assert.That(result.Problems.Length).IsEqualTo(1);
        await Assert.That(result.Problems[0].Clause).IsEqualTo("12.8");
        await Assert.That(result.PagesChanged).IsEqualTo(0);
    }

    /// <summary>Verifies that every reason an annotation was not drawn is told in words, once for those left alone and once for those taken out.</summary>
    /// <param name="reason">The reason.</param>
    /// <param name="removed">Whether the annotations were removed anyway.</param>
    /// <param name="clause">The clause of the standard the note cites.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(PdfFlattenSkipReason.Hidden, false, "12.5.3")]
    [Arguments(PdfFlattenSkipReason.NotShown, true, "12.5.3")]
    [Arguments(PdfFlattenSkipReason.NotPrinted, false, "12.5.3")]
    [Arguments(PdfFlattenSkipReason.NoAppearance, true, "12.5.5")]
    [Arguments(PdfFlattenSkipReason.UnusableAppearance, false, "12.5.5")]
    [Arguments(PdfFlattenSkipReason.LayerNotAllowed, true, "8.11")]
    [Arguments(PdfFlattenSkipReason.ProductionMark, false, "14.11")]
    [Arguments(PdfFlattenSkipReason.RedactionNotApplied, true, "12.5.6.23")]
    [Arguments(PdfFlattenSkipReason.NeedsFont, false, "12.5.5")]
    public async Task ToResult_SkippedAnnotations_AreToldWithTheirClause(PdfFlattenSkipReason reason, bool removed, string clause)
    {
        var report = Report([new(0, 0, Subtype, reason, removed), new(0, 1, Subtype, reason, removed)]);

        var result = HyperPdfFlattenCopyMapping.ToResult(report);

        await Assert.That(result.Notes.Length).IsEqualTo(1);
        await Assert.That(result.Notes[0].Clause).IsEqualTo(clause);
        await Assert.That(result.Notes[0].Description).StartsWith(removed ? "2 form fields " : "2 annotations ");
    }

    /// <summary>Verifies that a single skipped annotation is told in the singular.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ToResult_OneSkippedAnnotation_IsToldInTheSingular()
    {
        var result = HyperPdfFlattenCopyMapping.ToResult(Report([new(0, 0, Subtype, PdfFlattenSkipReason.Hidden, false)]));

        await Assert.That(result.Notes[0].Description).StartsWith("1 annotation was marked hidden");
    }

    /// <summary>Verifies that the counts, the removed form and the notes for removed form data and turned pages come through.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ToResult_FinishedFlatten_CarriesTheCountsAndTheExtraNotes()
    {
        var report = new PdfFlattenReport(PagesChanged, AnnotationsDrawn, WidgetsDrawn, 0, 0, 0, true, true, 0, 0, RotationsBaked, []);

        var result = HyperPdfFlattenCopyMapping.ToResult(report);

        await Assert.That(result.Flattened).IsTrue();
        await Assert.That(result.PagesChanged).IsEqualTo(PagesChanged);
        await Assert.That(result.AnnotationsFlattened).IsEqualTo(AnnotationsDrawn);
        await Assert.That(result.FormFieldsFlattened).IsEqualTo(WidgetsDrawn);
        await Assert.That(result.FormRemoved).IsTrue();
        await Assert.That(result.Notes.Select(static note => note.Clause)).IsEquivalentTo(["12.7.8", "8.3.4"]);
    }

    /// <summary>Makes a library report that only skipped some annotations.</summary>
    /// <param name="skipped">The annotations that were not drawn.</param>
    /// <returns>The report.</returns>
    private static PdfFlattenReport Report(PdfFlattenSkip[] skipped) => new(0, 0, 0, 0, 0, 0, false, false, 0, 0, 0, skipped);
}
