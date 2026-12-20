// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;

namespace HyperPdf.Speech.Melo;

/// <summary>Collects the sounds of a piece of text.</summary>
internal static class MeloPhones
{
    /// <summary>The characters g2p_en reads; it drops the rest.</summary>
    private static readonly SearchValues<char> Readable = SearchValues.Create("abcdefghijklmnopqrstuvwxyz'.,?!-");

    /// <summary>Adds a phone and the blank after it.</summary>
    /// <param name="input">The input.</param>
    /// <param name="phone">The packed phone.</param>
    internal static void AddPhone(MeloInput input, int phone)
    {
        input.Phones.Add(MeloSymbolTables.IdOf(phone));
        input.Tones.Add(MeloSymbolTables.ToneOf(phone) + MeloSymbols.EnglishToneStart);
        input.Languages.Add(MeloSymbols.English);
        input.Phones.Add(MeloSymbols.Blank);
        input.Tones.Add(0);
        input.Languages.Add(0);
    }

    /// <summary>Keeps the characters g2p_en reads: lower-case letters and . , ? ! ' -.</summary>
    /// <param name="word">The word.</param>
    /// <param name="kept">Receives the kept characters.</param>
    /// <param name="letters">Whether any letter was kept.</param>
    /// <returns>How many were kept.</returns>
    internal static int Keep(ReadOnlySpan<char> word, Span<char> kept, out bool letters)
    {
        var length = 0;
        letters = false;
        foreach (var c in word)
        {
            if (!Readable.Contains(c) || length >= kept.Length)
            {
                continue;
            }

            kept[length] = c;
            length++;
            letters |= char.IsAsciiLetterLower(c);
        }

        return length;
    }
}
