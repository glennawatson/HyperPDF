// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;
using HyperPdf.Core.Reading;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Checks the spelling of text being typed and works out what to offer for a misspelled word.</summary>
internal static class SpellingChecks
{
    /// <summary>How many corrections are offered, so the choice stays a short one.</summary>
    private const int MostOffered = 4;

    /// <summary>Checks a text.</summary>
    /// <param name="forms">The form of the tab, which knows the spell checker and the words kept.</param>
    /// <param name="text">The text.</param>
    /// <param name="before">The check of the text as it was before, whose corrections are used again while the same word is misspelled.</param>
    /// <param name="found">Filled with the misspelled words. The caller keeps the list, so a letter typed makes no new one.</param>
    /// <returns>What was found.</returns>
    internal static SpellingCheck Of(FormsViewModel forms, string text, SpellingCheck before, List<TextRange> found)
    {
        if (text.Length == 0 || !forms.ChecksSpelling)
        {
            return SpellingCheck.None;
        }

        found.Clear();
        forms.FindMisspelled(text, found);
        if (found.Count == 0)
        {
            return SpellingCheck.None;
        }

        var word = found[^1];
        return new(text, word, Suggestions(forms, text, word, before), CollectionsMarshal.AsSpan(found).SequenceEqual(before.Misspelled) ? before.Misspelled : [.. found]);
    }

    /// <summary>Makes the text a fix leaves.</summary>
    /// <param name="text">The text.</param>
    /// <param name="word">The word's place.</param>
    /// <param name="replacement">The correction.</param>
    /// <returns>The text with the word replaced, or as it was when the word is no longer inside it.</returns>
    internal static string Replace(string text, TextRange word, string replacement) =>
        word.Start < 0 || word.Start + word.Length > text.Length
            ? text
            : string.Concat(text.AsSpan(0, word.Start), replacement, text.AsSpan(word.Start + word.Length));

    /// <summary>Finds the corrections for a word. Looking them up is slow, so a word that was misspelled before keeps the ones it had.</summary>
    /// <param name="forms">The form of the tab.</param>
    /// <param name="text">The text.</param>
    /// <param name="word">The word's place.</param>
    /// <param name="before">The check before.</param>
    /// <returns>The corrections.</returns>
    private static string[] Suggestions(FormsViewModel forms, string text, TextRange word, SpellingCheck before)
    {
        if (!before.Word.IsEmpty && text.AsSpan(word.Start, word.Length).SequenceEqual(before.Text.AsSpan(before.Word.Start, before.Word.Length)))
        {
            return before.Suggestions;
        }

        var suggestions = new List<string>();
        forms.SuggestIn(text, word.Start, suggestions, out _);
        if (suggestions.Count > MostOffered)
        {
            suggestions.RemoveRange(MostOffered, suggestions.Count - MostOffered);
        }

        return [.. suggestions];
    }
}
