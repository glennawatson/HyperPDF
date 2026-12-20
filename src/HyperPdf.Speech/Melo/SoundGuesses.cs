// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace HyperPdf.Speech.Melo;

/// <summary>Works out the sound of a word the dictionary does not have.</summary>
internal static class SoundGuesses
{
    /// <summary>The grapheme id of a letter outside a to z.</summary>
    private const int UnknownGrapheme = 1;

    /// <summary>The grapheme id of the letter a.</summary>
    private const int FirstLetter = 3;

    /// <summary>Reads one array.</summary>
    /// <param name="weights">The weights file.</param>
    /// <param name="offset">The read position, moved past the array.</param>
    /// <returns>The array as rows and columns.</returns>
    /// <exception cref="InvalidDataException">Thrown when the file ends early.</exception>
    internal static SoundLayer Read(ReadOnlySpan<byte> weights, ref int offset)
    {
        if (offset + sizeof(int) > weights.Length)
        {
            throw new InvalidDataException("The spelling-to-sound weights are truncated.");
        }

        var rank = BinaryPrimitives.ReadInt32LittleEndian(weights[offset..]);
        offset += sizeof(int);
        var rows = 1;
        var columns = 1;
        for (var i = 0; i < rank; i++)
        {
            var size = BinaryPrimitives.ReadInt32LittleEndian(weights[offset..]);
            offset += sizeof(int);
            if (i == rank - 1)
            {
                columns = size;
            }
            else
            {
                rows *= size;
            }
        }

        var values = new float[rows * columns];
        var bytes = values.Length * sizeof(float);
        if (offset + bytes > weights.Length)
        {
            throw new InvalidDataException("The spelling-to-sound weights are truncated.");
        }

        for (var i = 0; i < values.Length; i++)
        {
            values[i] = BinaryPrimitives.ReadSingleLittleEndian(weights[(offset + (i * sizeof(float)))..]);
        }

        offset += bytes;
        return new(values, rows, columns);
    }

    /// <summary>Gets a letter's grapheme id.</summary>
    /// <param name="letter">The letter.</param>
    /// <returns>The id; letters outside a to z are unknown.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int Grapheme(char letter) => letter is >= 'a' and <= 'z' ? FirstLetter + (letter - 'a') : UnknownGrapheme;

    /// <summary>Multiplies two vectors.</summary>
    /// <param name="left">The first.</param>
    /// <param name="right">The second.</param>
    /// <returns>The dot product.</returns>
    internal static float Dot(ReadOnlySpan<float> left, ReadOnlySpan<float> right)
    {
        var lanes = Vector<float>.Count;
        var sums = Vector<float>.Zero;
        var i = 0;
        for (; i + lanes <= left.Length; i += lanes)
        {
            sums += new Vector<float>(left[i..]) * new Vector<float>(right[i..]);
        }

        var sum = Vector.Sum(sums);
        for (; i < left.Length; i++)
        {
            sum += left[i] * right[i];
        }

        return sum;
    }

    /// <summary>The logistic function.</summary>
    /// <param name="x">The input.</param>
    /// <returns>The output, 0 to 1.</returns>
    internal static float Sigmoid(float x) => 1F / (1F + MathF.Exp(-x));
}
