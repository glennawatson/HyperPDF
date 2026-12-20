// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Settings;
using HyperPdf.Core.Speech;
using HyperPdf.TestAssets;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Tests how Read Aloud finds its place in a page's text and names its choices.</summary>
public sealed class ReadAloudWordsTests
{
    /// <summary>A sentence of three words.</summary>
    private const string Text = "One two three.";

    /// <summary>A size is given in whole megabytes, never less than one.</summary>
    /// <param name="bytes">The size.</param>
    /// <param name="words">The words.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(10, "1 MB")]
    [Arguments(99_614_720, "95 MB")]
    public async Task SizeIsWorded(long bytes, string words) => await Assert.That(ReadAloudWords.Megabytes(bytes)).IsEqualTo(words);

    /// <summary>A remembered speed picks the nearest one offered.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task NearestSpeedIsPicked()
    {
        const double Near = 0.01;
        const double Fast = 100;
        var last = ReadAloudViewModel.SpeedValues.Length - 1;

        await Assert.That(ReadAloudWords.NearestSpeed(ReadAloudViewModel.SpeedValues[0] + Near)).IsEqualTo(0);
        await Assert.That(ReadAloudWords.NearestSpeed(Fast)).IsEqualTo(last);
        await Assert.That(ReadAloudWords.BuildSpeedNames()[ReadAloudWords.NearestSpeed(1)]).IsEqualTo("Normal speed");
        await Assert.That(ReadAloudWords.BuildSpeedNames()[last]).EndsWith("× speed");
    }

    /// <summary>Every voice is named with the engine that speaks it.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task VoicesAreNamedWithTheirEngine()
    {
        var names = ReadAloudWords.BuildVoiceNames();

        await Assert.That(names.Length).IsEqualTo(ReadAloudViewModel.Offered.Length);
        await Assert.That(names[0]).StartsWith($"{ReadAloudViewModel.Offered[0].EngineName}: {ReadAloudViewModel.Offered[0].Voice.Name}, ");
    }

    /// <summary>The word a share of the way through a sentence is found whole, and past the end gives the last word.</summary>
    /// <param name="fraction">How far through.</param>
    /// <param name="word">The word.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(0, "One")]
    [Arguments(0.25, "two")]
    [Arguments(0.4, "two")]
    [Arguments(2, "three.")]
    public async Task WordIsFoundByItsShare(double fraction, string word)
    {
        var range = ReadAloudWords.WordAt(Text, new(0, Text.Length), fraction);

        await Assert.That(Text.Substring(range.Start, range.Length)).IsEqualTo(word);
    }

    /// <summary>Blank text has no word.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task BlankTextHasNoWord() => await Assert.That(ReadAloudWords.WordAt("   ", new(0, 1), 0).Length).IsEqualTo(0);

    /// <summary>Reading starts at the sentence holding the character clicked.</summary>
    /// <param name="character">The character.</param>
    /// <param name="sentence">The sentence.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(0, 0)]
    [Arguments(12, 1)]
    [Arguments(99, 2)]
    public async Task SentenceIsFoundByItsCharacter(int character, int sentence)
    {
        const int Length = 10;
        List<SpeechSentence> sentences = [new(0, Length), new(Length, Length), new(Length + Length, Length)];

        await Assert.That(ReadAloudWords.SentenceAt(sentences, character)).IsEqualTo(sentence);
    }

    /// <summary>A character that is not read gives the nearest one that is.</summary>
    /// <param name="character">The character on the page.</param>
    /// <param name="offset">Its place in the reading text.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(5, 2)]
    [Arguments(8, 3)]
    [Arguments(0, 1)]
    public async Task NearestCharacterReadIsFound(int character, int offset)
    {
        const int Third = 5;
        const int Last = 9;

        await Assert.That(ReadAloudWords.ReadingOffset([-1, 1, Third, Last], character)).IsEqualTo(offset);
    }

    /// <summary>With no layout to follow, a page is read as the file gives its text.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task PlainTextKeepsItsOrder()
    {
        using var pages = await OpenPages.OpenAsync(TestPdf.Create(1));
        var document = pages.Tab.TryGetDocument()!;

        var plain = ReadAloudWords.LoadText(document, null, 0);
        var ordered = ReadAloudWords.LoadText(document, pages.Tab.GetReadingDocument(), 0);

        await Assert.That(plain.Text).IsEqualTo(document.GetText(0, 0, document.GetCharacterCount(0)));
        await Assert.That(plain.Map).IsEquivalentTo(Enumerable.Range(0, plain.Text.Length).ToArray());
        await Assert.That(ordered.Text).Contains(OpenPages.Word);
        await Assert.That(ordered.Map.Length).IsEqualTo(ordered.Text.Length);
    }

    /// <summary>The places of files that are gone are forgotten, and a list still full is started again.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ForgetsPlacesOfMissingFiles()
    {
        using var test = new TestServices();
        var kept = test.CreateDocument("kept.pdf", 1);
        var positions = new Dictionary<string, ReadingPosition>(StringComparer.Ordinal) { [kept] = new(0, 0), [$"{kept}.gone"] = new(0, 0) };

        ReadAloudWords.Prune(positions);
        var left = positions.Keys.ToArray();
        for (var i = 0; i < ReadAloudViewModel.MaxRememberedPositions; i++)
        {
            positions[test.CreateDocument($"{i}.pdf", [])] = new(0, 0);
        }

        ReadAloudWords.Prune(positions);

        await Assert.That(left).IsEquivalentTo([kept]);
        await Assert.That(positions).IsEmpty();
    }
}
