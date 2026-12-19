// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;

namespace HyperPdf.ViewModels.Finding;

/// <summary>Tells whether a match is a whole word.</summary>
internal static class WordEdges
{
    /// <summary>Checks that both ends of a match are outside a word.</summary>
    /// <param name="text">The full text.</param>
    /// <param name="start">The first character in the match.</param>
    /// <param name="end">The first character after the match.</param>
    /// <returns>Whether both ends are word boundaries.</returns>
    internal static bool IsWhole(string text, int start, int end) =>
        (start == 0 || !IsWordCharacter(text[start - 1])) && (end == text.Length || !IsWordCharacter(text[end]));

    /// <summary>Checks whether a character can join a word in landmark text.</summary>
    /// <param name="value">The character.</param>
    /// <returns>Whether the character is a word constituent.</returns>
    private static bool IsWordCharacter(char value) =>
        char.IsLetterOrDigit(value) || char.GetUnicodeCategory(value) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.ConnectorPunctuation;
}
