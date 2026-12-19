// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Speech.Melo;

namespace HyperPdf.Core.Tests.Speech.Melo;

/// <summary>Tests how text is prepared and cut up for a MeloTTS voice, and how its sound is trimmed.</summary>
public sealed class MeloPiecesTests
{
    /// <summary>The longest piece of text a voice reads at once.</summary>
    private const int Longest = 400;

    /// <summary>The samples a second.</summary>
    private const int Rate = 100;

    /// <summary>Gets the symbols of a small voice.</summary>
    private static ReadOnlySpan<byte> Table => """
        { "version": [1, 2], "symbols": ["_", "k", "ah", "V", ",", ".", "UNK"], "speakers": { "EN-AU": 4, "EN-US": 0 }, "sampleRate": 44100 }
        """u8;

    /// <summary>Camel case is split, brackets and double quotes dropped, single quotes straightened and all in lower case.</summary>
    /// <param name="text">The text.</param>
    /// <param name="prepared">The text as it is read.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments("openFile", "open file")]
    [Arguments("(Say) “hi”", "say hi")]
    [Arguments("It’s", "it's")]
    public async Task PreparesText(string text, string prepared) => await Assert.That(MeloPieces.Normalize(text, true)).IsEqualTo(prepared);

    /// <summary>Long text is cut at the last space that fits, or at the limit when there is none.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task CutsLongTextAtASpace()
    {
        const int Space = 390;
        var spaced = $"{new string('a', Space)} {new string('b', Longest)}";
        var solid = new string('a', Longest + Longest);

        await Assert.That(MeloPieces.NextPiece("short", 0)).IsEqualTo("short".Length);
        await Assert.That(MeloPieces.NextPiece(spaced, 0)).IsEqualTo(Space);
        await Assert.That(MeloPieces.NextPiece(solid, 0)).IsEqualTo(Longest);
        await Assert.That(MeloPieces.NextPiece(solid, Longest + 1)).IsEqualTo(Longest - 1);
    }

    /// <summary>The silence after speech is cut to a short pause, and speech to the end is kept whole.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task TrimsTheSilenceAfterSpeech()
    {
        const int Spoken = 10;
        const int Pause = 45;
        var samples = new List<float>(Enumerable.Repeat(1F, Spoken));
        var kept = MeloPieces.Trimmed(samples, Rate);
        samples.AddRange(Enumerable.Repeat(0F, Rate));

        await Assert.That(kept).IsEqualTo(Spoken);
        await Assert.That(MeloPieces.Trimmed(samples, Rate)).IsEqualTo(Spoken + Pause);
    }

    /// <summary>Each sound takes the meaning of the word piece it belongs to.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task LinesMeaningUpWithSounds()
    {
        var input = new MeloInput();
        MeloPhones.AddPhone(input, MeloSymbolTables.Pack(1, 0));
        input.PhonesPerToken.AddRange([1, 1]);
        const float Second = 0.5F;
        var hidden = new float[MeloEngine.BertWidth + MeloEngine.BertWidth];
        hidden[0] = 1;
        hidden[MeloEngine.BertWidth] = Second;

        var features = MeloPieces.AlignFeatures(hidden, input);

        await Assert.That(features[0]).IsEqualTo(1);
        await Assert.That(features[1]).IsEqualTo(Second);
        await Assert.That(features.Length).IsEqualTo(hidden.Length);
    }

    /// <summary>A sound is followed by a blank, with its tone counted from the first English one.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task SoundIsFollowedByABlank()
    {
        const int Phone = 5;
        var input = new MeloInput();

        MeloPhones.AddPhone(input, MeloSymbolTables.Pack(Phone, 1));
        var phones = string.Join(' ', input.Phones);
        var tones = string.Join(' ', input.Tones);
        var languages = string.Join(' ', input.Languages);
        input.Clear();

        await Assert.That(phones).IsEqualTo($"{Phone} {MeloSymbols.Blank}");
        await Assert.That(tones).IsEqualTo($"{MeloSymbols.EnglishToneStart + 1} 0");
        await Assert.That(languages).IsEqualTo($"{MeloSymbols.English} 0");
        await Assert.That(input.Phones).IsEmpty();
    }

    /// <summary>Only letters and the marks a voice reads are kept, up to the room there is.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task KeepsWhatTheVoiceReads()
    {
        const int Room = 4;
        var kept = new char[Room];

        var length = MeloPhones.Keep("a#b'cdef", kept, out var letters);
        var marks = MeloPhones.Keep("?!", kept, out var none);

        await Assert.That(length).IsEqualTo(Room);
        await Assert.That(letters).IsTrue();
        await Assert.That(marks).IsEqualTo("?!".Length);
        await Assert.That(none).IsFalse();
        await Assert.That(new string(kept)).IsEqualTo("?!'c");
    }

    /// <summary>A voice's table gives its symbols, speakers and sample rate, and turns dictionary sounds into symbols with a tone.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ReadsTheSymbolTable()
    {
        const int Symbols = 7;
        const int Australian = 4;
        const int Comma = 4;
        const int Ah = 2;
        const int MainStress = 2;
        var table = MeloSymbols.Load(Table);
        var stressed = table.FromDictionary("AH1");

        await Assert.That(table.Count).IsEqualTo(Symbols);
        await Assert.That(table.Speakers["EN-AU"]).IsEqualTo(Australian);
        await Assert.That(table.Name(1)).IsEqualTo("k");
        await Assert.That(MeloSymbolTables.IdOf(stressed)).IsEqualTo(Ah);
        await Assert.That(MeloSymbolTables.ToneOf(stressed)).IsEqualTo(MainStress);
        await Assert.That(table.FromPrediction("K")).IsEqualTo(1);
        await Assert.That(table.FromPrediction("<unk>")).IsEqualTo(table.Unknown);
        await Assert.That(table.FromDictionary("MUCHTOOLONG")).IsEqualTo(table.Unknown);
        await Assert.That(table.Symbol("、")).IsEqualTo(Comma);
        await Assert.That(table.Symbol("v")).IsEqualTo(Comma - 1);
        await Assert.That(static () => MeloSymbols.Load("{ \"symbols\": [], \"sampleRate\": 1 }"u8)).Throws<InvalidDataException>();
    }

    /// <summary>The dictionary gives each word's sounds, whatever case it is written in, and skips lines that are not words.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ReadsTheDictionary()
    {
        const int Words = 2;
        var table = MeloSymbols.Load(Table);
        var words = MeloLexicon.Load("CUK\tK AH1  K\nno tab\n\tK\nA\tAH0", table);

        var found = words.TryGet("cuk", out var phones);
        var sounds = string.Join(' ', phones.ToArray().Select(MeloSymbolTables.IdOf));
        var missing = words.TryGet("dog", out _);

        await Assert.That(words.Count).IsEqualTo(Words);
        await Assert.That(found).IsTrue();
        await Assert.That(sounds).IsEqualTo("1 2 1");
        await Assert.That(missing).IsFalse();
    }
}
