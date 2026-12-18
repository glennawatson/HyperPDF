// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Printing;
using HyperPdf.TestAssets;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.Features;

namespace HyperPdf.Engine.Tests;

/// <summary>Checks the transitions and advance times pages ask for are kept when pages are copied (ISO 32000-2 §12.4.4).</summary>
public sealed class PageTransitionSourceTests
{
    /// <summary>The seconds the first page stays.</summary>
    private const double WipeStay = 5;

    /// <summary>The seconds the third page stays.</summary>
    private const double PlainStay = 7;

    /// <summary>The page with a wipe.</summary>
    private const int WipePage = 0;

    /// <summary>The page with a split.</summary>
    private const int SplitPage = 1;

    /// <summary>The page with only an advance time.</summary>
    private const int PlainPage = 2;

    /// <summary>Gets a document of four pages: a wipe that stays 5 seconds, a split, a page with only an advance time, and a bare page.</summary>
    private static byte[] Slides => MiniPdf.Build(
        "<< /Type /Catalog /Pages 2 0 R >>",
        "<< /Type /Pages /Kids [3 0 R 4 0 R 5 0 R 6 0 R] /Count 4 >>",
        "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Dur 5 /Trans << /Type /Trans /S /Wipe /D 2 /Di 90 >> >>",
        "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Trans << /S /Split /D 0.5 /Dm /V /M /O >> >>",
        "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Dur 7 >>",
        "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] >>");

    /// <summary>Pages copied into a new document keep the transition and advance time they asked for.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task CopiedPagesKeepTheirTransitions()
    {
        var source = Path.Combine(Path.GetTempPath(), $"hyperpdf-slides-{Guid.NewGuid():N}.pdf");
        await File.WriteAllBytesAsync(source, Slides);
        try
        {
            using var run = ExportRun.Create(source, [SplitPage, WipePage, PlainPage], SheetLayout.Default);
            var copy = run.Output!.Library!;

            await Assert.That(run.Written).IsTrue();
            await Assert.That(PdfDocumentViewerPreferences.GetPresentation(copy, 0)?.StyleKind).IsEqualTo(PdfTransitionStyle.Split);
            await Assert.That(PdfDocumentViewerPreferences.GetPresentation(copy, 1)?.StyleKind).IsEqualTo(PdfTransitionStyle.Wipe);
            await Assert.That(PdfDocumentViewerPreferences.GetPresentation(copy, 1)?.AdvanceAfter).IsEqualTo(WipeStay);
            await Assert.That(PdfDocumentViewerPreferences.GetPresentation(copy, PlainPage)?.AdvanceAfter).IsEqualTo(PlainStay);
        }
        finally
        {
            File.Delete(source);
        }
    }
}
