// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using HyperPdf.Core.Documents;

namespace HyperPdf.ViewModels.Finding;

/// <summary>A query prepared once for both page text and local document landmarks.</summary>
internal sealed class FindQuery
{
    /// <summary>The comparison used for titles and comment text.</summary>
    private readonly CompareOptions _comparison;

    /// <summary>Initializes a new instance of the <see cref="FindQuery"/> class.</summary>
    /// <param name="text">The text the reader typed.</param>
    /// <param name="options">The matching options.</param>
    /// <param name="match">The choice from the search options window.</param>
    internal FindQuery(string text, SearchOptions options, int match)
    {
        Terms = match is SearchViewModel.AnyWord or SearchViewModel.AllWords
            ? [.. new HashSet<string>(text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal)]
            : [text];
        Options = options;
        RequireAll = match == SearchViewModel.AllWords;
        _comparison = (options & SearchOptions.MatchCase) != 0 ? CompareOptions.None : CompareOptions.IgnoreCase;
        if ((options & SearchOptions.IgnoreDiacritics) != 0)
        {
            _comparison |= CompareOptions.IgnoreNonSpace;
        }

        if ((options & SearchOptions.FoldCompatibility) != 0)
        {
            _comparison |= CompareOptions.IgnoreWidth;
        }
    }

    /// <summary>Gets the phrase or individual search terms.</summary>
    internal string[] Terms { get; }

    /// <summary>Gets the page search settings.</summary>
    internal SearchOptions Options { get; }

    /// <summary>Gets whether each term must occur in the same page, bookmark or note.</summary>
    internal bool RequireAll { get; }

    /// <summary>Checks a bookmark title or comment against the query.</summary>
    /// <param name="text">The text to check.</param>
    /// <returns>Whether the text matches.</returns>
    internal bool Matches(string text)
    {
        foreach (var term in Terms)
        {
            if (Contains(text, term) != RequireAll)
            {
                return !RequireAll;
            }
        }

        return RequireAll;
    }

    /// <summary>Checks that both ends of a match are outside a word.</summary>
    /// <param name="text">The full text.</param>
    /// <param name="start">The first character in the match.</param>
    /// <param name="end">The first character after the match.</param>
    /// <returns>Whether both ends are word boundaries.</returns>
    private static bool IsWhole(string text, int start, int end) =>
        (start == 0 || !IsWordCharacter(text[start - 1])) && (end == text.Length || !IsWordCharacter(text[end]));

    /// <summary>Checks whether a character can join a word in landmark text.</summary>
    /// <param name="value">The character.</param>
    /// <returns>Whether the character is a word constituent.</returns>
    private static bool IsWordCharacter(char value) =>
        char.IsLetterOrDigit(value) || char.GetUnicodeCategory(value) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.ConnectorPunctuation;

    /// <summary>Checks a term against the text and its word boundaries.</summary>
    /// <param name="text">The text to check.</param>
    /// <param name="term">The term to find.</param>
    /// <returns>Whether an occurrence passes the active matching settings.</returns>
    private bool Contains(string text, string term)
    {
        var comparison = CultureInfo.InvariantCulture.CompareInfo;
        var remaining = text.AsSpan();
        while (!remaining.IsEmpty)
        {
            var index = comparison.IndexOf(remaining, term, _comparison, out var length);
            if (index < 0 || length == 0)
            {
                return false;
            }

            var start = text.Length - remaining.Length + index;
            if ((Options & SearchOptions.WholeWord) == 0 || IsWhole(text, start, start + length))
            {
                return true;
            }

            remaining = remaining[(index + length)..];
        }

        return false;
    }
}
