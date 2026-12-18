// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdfLibrary.Accessibility;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.Structure.Tagged;

namespace HyperPdf.Engine;

/// <summary>Implements Accessibility over the document's owned state.</summary>
internal static class HyperPdfAccessibility
{
    /// <summary>Reads the document's PDF/UA claim and common accessibility faults. This is a reading report, not a validator.</summary>
    /// <param name="self">The owning document.</param>
    /// <param name="cancellation">A token that stops the work between elements and pages.</param>
    /// <returns>The report.</returns>
    /// <exception cref="ObjectDisposedException">The document is disposed.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    internal static PdfAccessibilityReport GetAccessibilityReport(HyperPdfDocument self, CancellationToken cancellation)
    {
        ObjectDisposedException.ThrowIf(self.IsDisposed, self);
        return PdfDocumentAccessibility.GetAccessibilityReport(self.Document, cancellation);
    }

    /// <summary>Collects accessibility findings, PDF/UA tag advice and declared WTPDF profile findings without duplicates.</summary>
    /// <param name="self">The owning document.</param>
    /// <param name="cancellation">A token that stops the work between elements and pages.</param>
    /// <returns>The combined list of tag problems.</returns>
    internal static List<DocumentTagProblem> GetTagProblems(HyperPdfDocument self, CancellationToken cancellation)
    {
        ObjectDisposedException.ThrowIf(self.IsDisposed, self);
        var document = self.Document;
        var report = PdfDocumentAccessibility.GetAccessibilityReport(document, cancellation);
        var advice = PdfDocumentTagAdvice.Get(document, cancellation);
        var wtpdf = PdfDocumentWtpdf.Check(document, cancellation);
        var pages = BuildElementPages(document);
        var problems = new List<DocumentTagProblem>(report.Findings.Count + advice.Length);
        var seen = new HashSet<ProblemKey>();
        foreach (var finding in report.Findings)
        {
            AddProblem(problems, seen, finding.Message, finding.PageIndex, finding.ElementId?.Number ?? 0);
        }

        foreach (var item in advice)
        {
            AddProblem(problems, seen, item.Message, PageOf(pages, item.ElementNumber), item.ElementNumber);
        }

        if (wtpdf.DeclaresReuse || wtpdf.DeclaresAccessibility)
        {
            foreach (var finding in wtpdf.Findings)
            {
                AddProblem(problems, seen, finding.Message, PageOf(pages, finding.ElementNumber), finding.ElementNumber);
            }
        }

        return problems;
    }

    /// <summary>Maps structure element object numbers to their zero-based page indices.</summary>
    /// <param name="document">The library document.</param>
    /// <returns>The element-to-page lookup.</returns>
    private static Dictionary<int, int> BuildElementPages(PdfDocument document)
    {
        var pages = new Dictionary<int, int>();
        if (PdfDocumentTagged.GetStructureTree(document) is not { } tree)
        {
            return pages;
        }

        var pending = new Stack<PdfStructureElement>(tree.Roots);
        while (pending.TryPop(out var element))
        {
            pages[element.Id.Number] = element.PageIndex;
            foreach (var kid in element.Kids)
            {
                if (kid.Element is { } child)
                {
                    pending.Push(child);
                }
            }
        }

        return pages;
    }

    /// <summary>Looks up a tag's page index, or -1 when the problem applies to the whole document.</summary>
    /// <param name="pages">The element-to-page lookup.</param>
    /// <param name="tagId">The structure element object number.</param>
    /// <returns>The zero-based page index, or -1.</returns>
    private static int PageOf(Dictionary<int, int> pages, int tagId) =>
        tagId > 0 && pages.TryGetValue(tagId, out var page) ? page : -1;

    /// <summary>Adds a problem if an identical entry has not already been recorded.</summary>
    /// <param name="problems">Receives unique problems.</param>
    /// <param name="seen">Tracks recorded keys.</param>
    /// <param name="message">The plain-language problem message.</param>
    /// <param name="pageIndex">The zero-based page index, or -1.</param>
    /// <param name="tagId">The structure element object number, or 0.</param>
    private static void AddProblem(List<DocumentTagProblem> problems, HashSet<ProblemKey> seen, string message, int pageIndex, int tagId)
    {
        if (seen.Add(new(message, pageIndex, tagId)))
        {
            problems.Add(new(message, pageIndex, tagId));
        }
    }

    /// <summary>Deduplication key for tag problems.</summary>
    /// <param name="Message">The message.</param>
    /// <param name="PageIndex">The page index.</param>
    /// <param name="TagId">The tag object number.</param>
    private readonly record struct ProblemKey(string Message, int PageIndex, int TagId);
}
