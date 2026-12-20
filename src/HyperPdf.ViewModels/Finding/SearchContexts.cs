// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;

namespace HyperPdf.ViewModels.Finding;

/// <summary>Finds the words around a search match.</summary>
internal static class SearchContexts
{
    /// <summary>The number of characters of context shown on each side of a hit.</summary>
    private const int ContextLength = 32;

    /// <summary>Gets the text around a hit.</summary>
    /// <param name="document">The document.</param>
    /// <param name="match">The match.</param>
    /// <returns>The context.</returns>
    internal static string GetContext(IDocument document, TextMatch match)
    {
        var start = Math.Max(0, match.Start - ContextLength);
        var end = Math.Min(document.GetCharacterCount(match.PageIndex), match.Start + match.Length + ContextLength);
        var text = document.GetText(match.PageIndex, start, end - start);
        return text.ReplaceLineEndings(" ").Trim();
    }
}
