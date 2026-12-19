// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdf.Core.Reading;
using HyperPdf.Core.Settings;
using HyperPdf.Core.Speech;

namespace HyperPdf.ViewModels.Reading;

/// <summary>Finds the words and sentences being read, and names the voices and speeds.</summary>
internal static class ReadAloudWords
{
    /// <summary>Bytes in a megabyte.</summary>
    private const double BytesPerMegabyte = 1024 * 1024;

    /// <summary>The index of normal speed in <see cref="ReadAloudViewModel.SpeedValues"/>.</summary>
    private const int NormalSpeedIndex = 2;

    /// <summary>Describes a size in megabytes.</summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>For example "95 MB".</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    internal static string Megabytes(long bytes) => UiText.Format("{0:0} MB", Math.Max(1, Math.Round(bytes / BytesPerMegabyte)));

    /// <summary>Finds the offered speed nearest a remembered one.</summary>
    /// <param name="speed">The speed.</param>
    /// <returns>The index in <see cref="ReadAloudViewModel.SpeedValues"/>.</returns>
    internal static int NearestSpeed(double speed)
    {
        var nearest = NormalSpeedIndex;
        for (var i = 0; i < ReadAloudViewModel.SpeedValues.Length; i++)
        {
            if (Math.Abs(ReadAloudViewModel.SpeedValues[i] - speed) < Math.Abs(ReadAloudViewModel.SpeedValues[nearest] - speed))
            {
                nearest = i;
            }
        }

        return nearest;
    }

    /// <summary>Gets a page's text in reading order, or as the engine gives it when the layout is unknown.</summary>
    /// <param name="document">The document.</param>
    /// <param name="reading">The reading order, if available.</param>
    /// <param name="page">The page.</param>
    /// <returns>The text and the page character index of each of its characters.</returns>
    internal static (string Text, int[] Map) LoadText(IDocument document, ReadingDocument? reading, int page)
    {
        if (reading is not null)
        {
            var flattened = ReadingDocument.Flatten(reading.GetPage(page), out var map);
            return (flattened, map);
        }

        var text = document.GetText(page, 0, document.GetCharacterCount(page));
        var identity = new int[text.Length];
        for (var i = 0; i < identity.Length; i++)
        {
            identity[i] = i;
        }

        return (text, identity);
    }

    /// <summary>Finds where a page character is in the reading text: the same character, or the nearest one read.</summary>
    /// <param name="map">The reading text's page character indices.</param>
    /// <param name="charIndex">The page character.</param>
    /// <returns>The offset in the reading text.</returns>
    internal static int ReadingOffset(int[] map, int charIndex)
    {
        var best = 0;
        var bestDistance = int.MaxValue;
        for (var i = 0; i < map.Length && bestDistance > 0; i++)
        {
            var distance = map[i] < 0 ? int.MaxValue : Math.Abs(map[i] - charIndex);
            if (distance >= bestDistance)
            {
                continue;
            }

            best = i;
            bestDistance = distance;
        }

        return best;
    }

    /// <summary>Finds the word a share of the way through a sentence.</summary>
    /// <param name="text">The page's reading text.</param>
    /// <param name="sentence">The sentence.</param>
    /// <param name="fraction">How far through it, from 0 to 1.</param>
    /// <returns>The word.</returns>
    internal static TextRange WordAt(string text, SpeechSentence sentence, double fraction)
    {
        var end = Math.Min(text.Length, sentence.Start + sentence.Length);
        var at = Math.Clamp(sentence.Start + (int)(fraction * sentence.Length), sentence.Start, Math.Max(sentence.Start, end - 1));
        while (at < end && char.IsWhiteSpace(text[at]))
        {
            at++;
        }

        var start = at;
        while (start > sentence.Start && !char.IsWhiteSpace(text[start - 1]))
        {
            start--;
        }

        var stop = at;
        while (stop < end && !char.IsWhiteSpace(text[stop]))
        {
            stop++;
        }

        return stop > start ? new(start, stop - start) : TextRange.None;
    }

    /// <summary>Finds the sentence holding a character.</summary>
    /// <param name="sentences">The sentences.</param>
    /// <param name="charIndex">The character.</param>
    /// <returns>The sentence index; the last sentence starting before the character.</returns>
    internal static int SentenceAt(List<SpeechSentence> sentences, int charIndex)
    {
        var found = 0;
        for (var i = 0; i < sentences.Count && sentences[i].Start <= charIndex; i++)
        {
            found = i;
        }

        return found;
    }

    /// <summary>Names every voice offered, with the engine that speaks it first.</summary>
    /// <returns>The names, in the order of <see cref="ReadAloudViewModel.Offered"/>.</returns>
    internal static string[] BuildVoiceNames()
    {
        var names = new string[ReadAloudViewModel.Offered.Length];
        for (var i = 0; i < ReadAloudViewModel.Offered.Length; i++)
        {
            names[i] = $"{ReadAloudViewModel.Offered[i].EngineName}: {ReadAloudViewModel.Offered[i].Voice.Name}, {ReadAloudViewModel.Offered[i].Voice.Description}";
        }

        return names;
    }

    /// <summary>Names the speeds offered.</summary>
    /// <returns>For example "Normal speed" and "1.25× speed".</returns>
    internal static string[] BuildSpeedNames()
    {
        var names = new string[ReadAloudViewModel.SpeedValues.Length];
        for (var i = 0; i < names.Length; i++)
        {
            names[i] = i == NormalSpeedIndex ? UiText.Get("Normal speed") : UiText.Format("{0:0.##}× speed", ReadAloudViewModel.SpeedValues[i]);
        }

        return names;
    }

    /// <summary>Forgets documents that have gone; if that is not enough, starts the list afresh.</summary>
    /// <param name="positions">The remembered positions.</param>
    internal static void Prune(Dictionary<string, ReadingPosition> positions)
    {
        var gone = new List<string>();
        foreach (var path in positions.Keys)
        {
            if (!File.Exists(path))
            {
                gone.Add(path);
            }
        }

        foreach (var path in gone)
        {
            _ = positions.Remove(path);
        }

        if (positions.Count >= ReadAloudViewModel.MaxRememberedPositions)
        {
            positions.Clear();
        }
    }
}
