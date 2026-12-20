// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>Words the pages of a document part.</summary>
internal static class DocumentPartText
{
    /// <summary>Puts a page range into words.</summary>
    /// <param name="start">The zero based first page, or <see langword="null"/>.</param>
    /// <param name="end">The zero based last page, or <see langword="null"/>.</param>
    /// <returns>The words, such as "Page 4" or "Pages 2 to 3"; empty for none.</returns>
    internal static string DescribePages(int? start, int? end)
    {
        if (start is not { } first)
        {
            return string.Empty;
        }

        var last = Math.Max(first, end ?? first);
        return first == last ? UiText.Format("Page {0}", first + 1) : UiText.Format("Pages {0} to {1}", first + 1, last + 1);
    }

    /// <summary>Finds the page the first part that has one starts on.</summary>
    /// <param name="children">The parts.</param>
    /// <returns>The page, or <see langword="null"/>.</returns>
    internal static int? FirstTarget(ReadOnlySpan<PartItemViewModel> children)
    {
        foreach (var child in children)
        {
            if (child.TargetPage is { } page)
            {
                return page;
            }
        }

        return null;
    }

    /// <summary>Says an entry as a screen reader should.</summary>
    /// <param name="part">The part.</param>
    /// <param name="pages">The pages in words.</param>
    /// <returns>The words.</returns>
    internal static string Speak(DocumentPart part, string pages)
    {
        var spoken = pages.Length == 0 ? part.Name : $"{part.Name}, {pages}";
        return part.Details.Length == 0 ? spoken : $"{spoken}. {part.Details}";
    }
}
