// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Words what comparing two documents found.</summary>
internal static class CompareResults
{
    /// <summary>Converts an engine comparison report into view-model differences.</summary>
    /// <param name="report">The engine comparison report.</param>
    /// <returns>The view-model outcome.</returns>
    internal static CompareOutcome ToOutcome(DocumentComparisonReport report)
    {
        var pages = new List<ComparedPage>(report.Pages.Count);
        foreach (var page in report.Pages)
        {
            pages.Add(new(page.Page, page.WordsAdded, page.WordsRemoved)
            {
                LookChange = page.LookChange,
                Kind = page.Kind,
                OtherPage = page.AfterPage,
                RotationChanged = page.RotationChanged,
                ChangedRegions = page.ChangedRegions,
            });
        }

        return new(pages, [..report.Metadata]);
    }

    /// <summary>Builds the summary line for a completed comparison.</summary>
    /// <param name="found">The completed comparison outcome.</param>
    /// <returns>The plain-language summary.</returns>
    internal static string BuildResultText(CompareOutcome found)
    {
        if (found.Pages.Count == 0 && found.Metadata.Length == 0)
        {
            return UiText.Get("The words and the look of the two documents are the same.");
        }

        if (found.Pages.Count == 0)
        {
            return UiText.Format("The pages look and read the same; {0} document properties differ.", found.Metadata.Length);
        }

        return found.Metadata.Length == 0
            ? UiText.Format("{0} pages differ in their words or in how they look. Text in pictures is not compared.", found.Pages.Count)
            : UiText.Format("{0} pages and {1} document properties differ. Text in pictures is not compared.", found.Pages.Count, found.Metadata.Length);
    }
}
