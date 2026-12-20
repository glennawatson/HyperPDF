// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Speech.English;

namespace HyperPdf.Core.Tests.Speech;

/// <summary>Tests how text is cut into words and pauses before it is spoken, and how small words change with the next one.</summary>
public sealed class EnglishWordsTests
{
    /// <summary>Small words sound different before a vowel, before a consonant and at the end of a phrase.</summary>
    /// <param name="word">The word.</param>
    /// <param name="next">The next word, or empty for none.</param>
    /// <param name="phonemes">The sounds, or <see langword="null"/> when the word has no special sound there.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments("a", "dog", "ɐ")]
    [Arguments("A", "", null)]
    [Arguments("an", "egg", "ɐn")]
    [Arguments("I", "am", "ˌI")]
    [Arguments("the", "egg", "ði")]
    [Arguments("The", "dog", "ðə")]
    [Arguments("to", "eat", "tʊ")]
    [Arguments("To", "run", "tə")]
    [Arguments("to", "", null)]
    [Arguments("in", "time", "ɪn")]
    [Arguments("In", "", "ˈɪn")]
    [Arguments("dog", "", null)]
    public async Task SmallWordsFollowTheNextWord(string word, string next, string? phonemes) =>
        await Assert.That(EnglishWords.SpecialCase(word, next, next.Length > 0)).IsEqualTo(phonemes);

    /// <summary>Text is cut into words, with numbers and symbols said as words and marks kept as pauses.</summary>
    /// <param name="text">The text.</param>
    /// <param name="tokens">The words and pauses.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments("Wait... don't", "Wait|…|don't")]
    [Arguments("one - two", "one|—|two")]
    [Arguments("one – two", "one|—|two")]
    [Arguments("well-known", "well|known")]
    [Arguments("5% & more", "five|percent|and|more")]
    [Arguments("#~", "")]
    public async Task TextIsCutIntoWordsAndPauses(string text, string tokens)
    {
        var found = new List<EnglishToken>();

        EnglishWords.Tokenize(text, found);

        await Assert.That(string.Join('|', found.Select(token => EnglishWords.TextOf(token, text).ToString()))).IsEqualTo(tokens);
    }

    /// <summary>Only short words in capitals are spelled out, and the second part of a compound has the weaker stress.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task AcronymsAndCompounds()
    {
        await Assert.That(EnglishWords.IsAcronym("PDF")).IsTrue();
        await Assert.That(EnglishWords.IsAcronym("Pdf")).IsFalse();
        await Assert.That(EnglishWords.IsAcronym("A")).IsFalse();
        await Assert.That(EnglishWords.Demote("ˈbʊkˌkeɪs")).IsEqualTo("ˌbʊkkeɪs");
        await Assert.That(EnglishWords.Demote("ðə")).IsEqualTo("ðə");
    }
}
