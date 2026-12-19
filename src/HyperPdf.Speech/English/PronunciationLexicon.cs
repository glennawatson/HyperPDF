// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace HyperPdf.Speech.English;

/// <summary>
/// The misaki pronunciation dictionaries (Apache-2.0): words to the phonemes Kokoro was trained on. The hand checked
/// "gold" entries win over the larger "silver" set. Words with several pronunciations keep their default one.
/// </summary>
[DebuggerDisplay("PronunciationLexicon: {Count} words")]
internal sealed class PronunciationLexicon
{
    /// <summary>The pronunciations.</summary>
    private readonly Dictionary<string, string> _words;

    /// <summary>Looks words up from a span of characters, so no string is made to ask.</summary>
    private readonly Dictionary<string, string>.AlternateLookup<ReadOnlySpan<char>> _lookup;

    /// <summary>Initializes a new instance of the <see cref="PronunciationLexicon"/> class.</summary>
    /// <param name="words">The pronunciations.</param>
    private PronunciationLexicon(Dictionary<string, string> words)
    {
        _words = words;
        _lookup = words.GetAlternateLookup<ReadOnlySpan<char>>();
    }

    /// <summary>Gets the number of words.</summary>
    internal int Count => _words.Count;

    /// <summary>Reads the dictionaries; the first wins where both have a word.</summary>
    /// <param name="dictionaries">The JSON dictionaries, gold first.</param>
    /// <returns>The lexicon.</returns>
    internal static PronunciationLexicon Load(params ReadOnlySpan<byte[]> dictionaries)
    {
        var words = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var json in dictionaries)
        {
            LexiconReading.Read(json, words);
        }

        LexiconReading.Grow(words);
        return new(words);
    }

    /// <summary>Looks a word up exactly.</summary>
    /// <param name="word">The word.</param>
    /// <param name="phonemes">The phonemes.</param>
    /// <returns><see langword="true"/> when found.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool TryGet(scoped ReadOnlySpan<char> word, [NotNullWhen(true)] out string? phonemes) => _lookup.TryGetValue(word, out phonemes);
}
