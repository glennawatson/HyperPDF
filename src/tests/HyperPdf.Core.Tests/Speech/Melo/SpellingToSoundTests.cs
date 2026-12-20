// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Speech.Melo;

namespace HyperPdf.Core.Tests.Speech.Melo;

/// <summary>Tests the spelling-to-sound network with a tiny network made by hand, so no voice needs to be downloaded.</summary>
public sealed class SpellingToSoundTests
{
    /// <summary>The letters the network reads: padding, unknown, end and a to z.</summary>
    private const int Letters = 29;

    /// <summary>The phones the network writes.</summary>
    private const int Phones = 74;

    /// <summary>The gates of each step.</summary>
    private const int Gates = 3;

    /// <summary>The place of the gate that makes the new state.</summary>
    private const int NewGate = 2;

    /// <summary>The place of the end mark among the phones.</summary>
    private const int EndMark = 3;

    /// <summary>The place of K among the phones.</summary>
    private const int K = 45;

    /// <summary>A bias that drives a state to one.</summary>
    private const float Strong = 20;

    /// <summary>How much the end mark gains from the state, so it wins on the third step.</summary>
    private const float EndWeight = 4;

    /// <summary>The dimensions of a matrix.</summary>
    private const int MatrixRank = 2;

    /// <summary>The bias of the end mark, so K wins the first two steps.</summary>
    private const float EndBias = -2.2F;

    /// <summary>The network writes K until its state makes the end mark win.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task WritesPhonesUntilTheEndMark()
    {
        var network = new SpellingToSound(Weights(Phones, EndWeight));
        var phones = new List<string>();

        network.Predict("cat-", phones);
        var first = string.Join(' ', phones);
        phones.Clear();
        network.Predict("cat-", phones);

        await Assert.That(network.Hidden).IsEqualTo(1);
        await Assert.That(first).IsEqualTo("K K");
        await Assert.That(string.Join(' ', phones)).IsEqualTo(first);
    }

    /// <summary>A network that never writes the end mark stops at the most phones a word has.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task StopsAtTheMostPhones()
    {
        const int Most = 20;
        var network = new SpellingToSound(Weights(Phones, 0));
        var phones = new List<string>();

        network.Predict("a", phones);

        await Assert.That(phones.Count).IsEqualTo(Most);
    }

    /// <summary>Weights that are cut short or have another shape are refused.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task RefusesDamagedWeights()
    {
        var whole = Weights(Phones, EndWeight);

        await Assert.That(static () => new SpellingToSound([])).Throws<InvalidDataException>();
        await Assert.That(() => new SpellingToSound(whole.AsSpan(0, whole.Length - 1))).Throws<InvalidDataException>();
        await Assert.That(static () => new SpellingToSound(Weights(1, EndWeight))).Throws<InvalidDataException>();
    }

    /// <summary>The vector product is the same as adding up each pair, however long the vectors are.</summary>
    /// <param name="length">The length.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(0)]
    [Arguments(3)]
    [Arguments(37)]
    public async Task MultipliesEveryPair(int length)
    {
        var left = new float[length];
        var right = new float[length];
        var expected = 0F;
        for (var i = 0; i < length; i++)
        {
            left[i] = i;
            right[i] = i + 1;
            expected += i * (i + 1F);
        }

        await Assert.That(SoundGuesses.Dot(left, right)).IsEqualTo(expected);
    }

    /// <summary>Writes the arrays of a network with one hidden unit.</summary>
    /// <param name="phones">The phones it writes.</param>
    /// <param name="end">How much the end mark gains from the state.</param>
    /// <returns>The weights file.</returns>
    private static byte[] Weights(int phones, float end)
    {
        using var file = new MemoryStream();
        using var writer = new BinaryWriter(file);
        Matrix(writer, Letters, []);
        Matrix(writer, Gates, []);
        Matrix(writer, Gates, []);
        Vector(writer, Gates, []);
        Vector(writer, Gates, []);
        Matrix(writer, phones, []);
        Matrix(writer, Gates, []);
        Matrix(writer, Gates, []);
        Vector(writer, Gates, new() { [NewGate] = Strong });
        Vector(writer, Gates, []);
        Matrix(writer, phones, new() { [EndMark] = end });
        Vector(writer, phones, new() { [K] = 1, [EndMark] = EndBias });
        return file.ToArray();
    }

    /// <summary>Writes an array of one column.</summary>
    /// <param name="writer">Receives the array.</param>
    /// <param name="rows">The rows.</param>
    /// <param name="values">The values that are not zero, by row.</param>
    private static void Matrix(BinaryWriter writer, int rows, Dictionary<int, float> values)
    {
        writer.Write(MatrixRank);
        writer.Write(rows);
        writer.Write(1);
        Values(writer, rows, values);
    }

    /// <summary>Writes an array of one dimension.</summary>
    /// <param name="writer">Receives the array.</param>
    /// <param name="length">The length.</param>
    /// <param name="values">The values that are not zero, by place.</param>
    private static void Vector(BinaryWriter writer, int length, Dictionary<int, float> values)
    {
        writer.Write(1);
        writer.Write(length);
        Values(writer, length, values);
    }

    /// <summary>Writes the values of an array.</summary>
    /// <param name="writer">Receives the values.</param>
    /// <param name="length">How many there are.</param>
    /// <param name="values">The values that are not zero, by place.</param>
    private static void Values(BinaryWriter writer, int length, Dictionary<int, float> values)
    {
        for (var i = 0; i < length; i++)
        {
            writer.Write(values.GetValueOrDefault(i));
        }
    }
}
