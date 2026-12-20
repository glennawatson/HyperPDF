// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace HyperPdf.Speech.English;

/// <summary>Splits English text into words, numbers and pauses.</summary>
internal static class EnglishWords
{
    /// <summary>The primary stress mark.</summary>
    private const char Primary = 'ˈ';

    /// <summary>The secondary stress mark as text.</summary>
    private const string SecondaryText = "ˌ";

    /// <summary>Symbols said as words.</summary>
    private static readonly Dictionary<char, string> Symbols =
        new() { ['%'] = "percent", ['&'] = "and", ['+'] = "plus", ['@'] = "at", ['='] = "equals" };

    /// <summary>Punctuation the voice uses for pauses and tone, as strings so tokens share them.</summary>
    private static readonly Dictionary<char, string> PauseMarks = BuildPauseMarks();

    /// <summary>Turns primary stress into secondary, for the second part of a compound or a spelled letter.</summary>
    /// <param name="phonemes">The phonemes.</param>
    /// <returns>The phonemes with only secondary stress.</returns>
    internal static string Demote(string phonemes) =>
        phonemes.Contains(Primary, StringComparison.Ordinal) ? phonemes.Replace(SecondaryText, string.Empty, StringComparison.Ordinal).Replace(Primary, EnglishPhonemizer.Secondary) : phonemes;

    /// <summary>Determines whether a word is an acronym to spell out, such as "PDF".</summary>
    /// <param name="word">The word.</param>
    /// <returns><see langword="true"/> for short all-capital words.</returns>
    internal static bool IsAcronym(ReadOnlySpan<char> word) => word.Length is > 1 and < EnglishPhonemizer.MaxSpelled && word.IndexOfAnyExceptInRange('A', 'Z') < 0;

    /// <summary>Determines whether a word follows a token, with no pause between.</summary>
    /// <param name="tokens">The tokens.</param>
    /// <param name="index">The current token.</param>
    /// <returns><see langword="true"/> when the next token is a word.</returns>
    internal static bool HasNextWord(List<EnglishToken> tokens, int index) => index + 1 < tokens.Count && !tokens[index + 1].IsPause;

    /// <summary>Gets a token's characters, from the text it was read from or from the text it carries.</summary>
    /// <param name="token">The token.</param>
    /// <param name="text">The text the tokens were read from.</param>
    /// <returns>The characters.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static ReadOnlySpan<char> TextOf(in EnglishToken token, ReadOnlySpan<char> text) =>
        token.Text is null ? text.Slice(token.Start, token.Length) : token.Text.AsSpan(token.Start, token.Length);

    /// <summary>Splits text into words and pause marks, saying numbers and symbols as words.</summary>
    /// <param name="text">The text.</param>
    /// <param name="tokens">Receives the tokens.</param>
    internal static void Tokenize(ReadOnlySpan<char> text, List<EnglishToken> tokens)
    {
        var i = 0;
        while (i < text.Length)
        {
            var c = text[i];
            if (char.IsLetter(c))
            {
                var end = WordEnd(text, i);
                tokens.Add(new(null, i, end - i, false));
                i = end;
            }
            else if (char.IsAsciiDigit(c))
            {
                var end = NumberEnd(text, i);
                var words = new EnglishTokenSink(tokens);
                NumberWords.Say(text.Slice(i, end - i), ref words);
                i = end;
            }
            else
            {
                AddMark(tokens, text, ref i);
            }
        }
    }

    /// <summary>Builds the pause marks as strings.</summary>
    /// <returns>The marks.</returns>
    internal static Dictionary<char, string> BuildPauseMarks()
    {
        var marks = new Dictionary<char, string>();
        foreach (var c in ";:,.!?—…\"()“”")
        {
            marks[c] = c.ToString();
        }

        return marks;
    }

    /// <summary>Says the small words whose sound depends on what follows.</summary>
    /// <param name="word">The word.</param>
    /// <param name="next">The next word.</param>
    /// <param name="hasNext">Whether a word follows.</param>
    /// <returns>The phonemes, or <see langword="null"/> when the word is not special.</returns>
    internal static string? SpecialCase(ReadOnlySpan<char> word, ReadOnlySpan<char> next, bool hasNext) => word switch
    {
        "a" or "A" when hasNext => "ɐ",
        "an" or "An" => "ɐn",
        "I" => "ˌI",
        "the" or "The" => StartsWithVowel(next) ? "ði" : "ðə",
        "to" or "To" when hasNext => StartsWithVowel(next) ? "tʊ" : "tə",
        "in" or "In" => hasNext ? "ɪn" : "ˈɪn",
        _ => null,
    };

    /// <summary>Determines whether the next word starts with a vowel sound, judged by its first letter.</summary>
    /// <param name="next">The next word.</param>
    /// <returns><see langword="true"/> for a vowel.</returns>
    private static bool StartsWithVowel(ReadOnlySpan<char> next) => !next.IsEmpty && "aeiouAEIOU".Contains(next[0], StringComparison.Ordinal);

    /// <summary>Adds a pause mark or a symbol's word, skipping anything else.</summary>
    /// <param name="tokens">The tokens.</param>
    /// <param name="text">The text.</param>
    /// <param name="index">The character; moved past what was read.</param>
    private static void AddMark(List<EnglishToken> tokens, ReadOnlySpan<char> text, ref int index)
    {
        if (text[index..].StartsWith("..."))
        {
            tokens.Add(new("…", 0, 1, true));
            index += "...".Length;
            return;
        }

        var c = text[index];
        index++;
        if (Symbols.TryGetValue(c, out var word))
        {
            tokens.Add(new(word, 0, word.Length, false));
            return;
        }

        if (MarkFor(c, text, index) is { } mark)
        {
            tokens.Add(new(mark, 0, mark.Length, true));
        }
    }

    /// <summary>Gets the pause mark a character stands for.</summary>
    /// <param name="c">The character.</param>
    /// <param name="text">The text.</param>
    /// <param name="next">The index after the character.</param>
    /// <returns>The mark, or <see langword="null"/> for a character the voice ignores.</returns>
    private static string? MarkFor(char c, ReadOnlySpan<char> text, int next)
    {
        if (c is '–' or '—' || IsSpacedHyphen(c, text, next))
        {
            return "—";
        }

        return c is '\'' or '‘' or '’' ? "\"" : PauseMarks.GetValueOrDefault(c);
    }

    /// <summary>Determines whether a hyphen stands alone as a dash.</summary>
    /// <param name="c">The character.</param>
    /// <param name="text">The text.</param>
    /// <param name="next">The index after it.</param>
    /// <returns><see langword="true"/> for a hyphen followed by a space.</returns>
    private static bool IsSpacedHyphen(char c, ReadOnlySpan<char> text, int next) => c == '-' && next < text.Length && char.IsWhiteSpace(text[next]);

    /// <summary>Finds the end of a word: letters, with apostrophes inside it.</summary>
    /// <param name="text">The text.</param>
    /// <param name="start">The first letter.</param>
    /// <returns>The index after the word.</returns>
    private static int WordEnd(ReadOnlySpan<char> text, int start)
    {
        var end = start;
        while (end < text.Length && (char.IsLetter(text[end]) || (text[end] is '\'' or '’' && end + 1 < text.Length && char.IsLetter(text[end + 1]))))
        {
            end++;
        }

        return end;
    }

    /// <summary>Finds the end of a number: digits, with commas and a decimal point between digits.</summary>
    /// <param name="text">The text.</param>
    /// <param name="start">The first digit.</param>
    /// <returns>The index after the number.</returns>
    private static int NumberEnd(ReadOnlySpan<char> text, int start)
    {
        var end = start;
        while (end < text.Length && (char.IsAsciiDigit(text[end]) || (text[end] is ',' or '.' && end + 1 < text.Length && char.IsAsciiDigit(text[end + 1]))))
        {
            end++;
        }

        return end;
    }
}
