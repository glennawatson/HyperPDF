// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Core.Spelling;

/// <summary>Gives a suggestion the capitals of the word it replaces.</summary>
internal static class SuggestionCase
{
    /// <summary>The capital letters, to tell a word written all in capitals.</summary>
    private static readonly System.Buffers.SearchValues<char> UpperCase = System.Buffers.SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZÀÁÂÃÄÅÆÇÈÉÊËÌÍÎÏÐÑÒÓÔÕÖØÙÚÛÜÝÞ");

    /// <summary>Gives a correction the misspelling's capitals: a first capital, or all capitals.</summary>
    /// <param name="typed">The misspelling.</param>
    /// <param name="correction">The correction in lower case.</param>
    /// <returns>The correction as it should be written.</returns>
    internal static string MatchCase(string typed, string correction)
    {
        if (typed.Length > 1 && !typed.AsSpan().ContainsAnyExcept(UpperCase))
        {
            return correction.ToUpperInvariant();
        }

        return char.IsUpper(typed[0]) ? string.Concat(correction[..1].ToUpperInvariant(), correction.AsSpan(1)) : correction;
    }
}
