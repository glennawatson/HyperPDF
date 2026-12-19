// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;

namespace HyperPdf.Speech.Melo;

/// <summary>Says what kind of character one is to the word splitter.</summary>
internal static class WordPieceCharacters
{
    /// <summary>Determines whether a character is punctuation as BERT counts it: ASCII symbols and Unicode punctuation.</summary>
    /// <param name="c">The character.</param>
    /// <returns><see langword="true"/> for punctuation.</returns>
    internal static bool IsPunctuation(char c) =>
        c is > ' ' and < '\u007F' ? !char.IsAsciiLetterOrDigit(c) : char.IsPunctuation(c);

    /// <summary>Determines whether a character is a Chinese, Japanese or Korean ideograph, which BERT treats as a word.</summary>
    /// <param name="c">The character.</param>
    /// <returns><see langword="true"/> for an ideograph.</returns>
    internal static bool IsIdeograph(char c) =>
        c is (>= '一' and <= '鿿') or (>= '㐀' and <= '䶿') or (>= '豈' and <= '﫿');

    /// <summary>Determines whether BERT drops a character: nulls, replacement characters, accents and control characters.</summary>
    /// <param name="c">The character, already known not to be white space.</param>
    /// <returns><see langword="true"/> when dropped.</returns>
    internal static bool IsDropped(char c) =>
        c is '\0' or '\uFFFD'
        || CharUnicodeInfo.GetUnicodeCategory(c) is UnicodeCategory.NonSpacingMark or UnicodeCategory.Control or UnicodeCategory.Format;
}
