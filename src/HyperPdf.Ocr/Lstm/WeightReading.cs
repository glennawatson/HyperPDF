// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Numerics;

namespace HyperPdf.Ocr.Lstm;

/// <summary>Reads the numbers of a trained network.</summary>
internal static class WeightReading
{
    /// <summary>The scale an 8 bit weight is stored with.</summary>
    private const float IntegerRange = 127F;

    /// <summary>The most rows or columns a matrix may have.</summary>
    private const uint MaxDimension = ushort.MaxValue;

    /// <summary>Joins matrices that take the same inputs into one that gives all their outputs, one matrix's after another's.</summary>
    /// <param name="matrices">The matrices.</param>
    /// <returns>The joined matrix.</returns>
    /// <exception cref="InvalidDataException">The matrices take different numbers of inputs.</exception>
    internal static WeightMatrix Join(WeightMatrix[] matrices)
    {
        ArgumentNullException.ThrowIfNull(matrices);
        var inputs = matrices[0].Inputs;
        var outputs = 0;
        foreach (var matrix in matrices)
        {
            outputs += matrix.Outputs;
            if (matrix.Inputs != inputs)
            {
                throw new InvalidDataException("Matrices that are joined must take the same number of inputs.");
            }
        }

        var padded = PadOutputs(outputs);
        var weights = new float[inputs * padded];
        var bias = new float[padded];
        var offset = 0;
        foreach (var matrix in matrices)
        {
            for (var k = 0; k < inputs; k++)
            {
                matrix.Weights.AsSpan(k * matrix.PaddedOutputs, matrix.Outputs).CopyTo(weights.AsSpan((k * padded) + offset, matrix.Outputs));
            }

            matrix.Bias.AsSpan(0, matrix.Outputs).CopyTo(bias.AsSpan(offset, matrix.Outputs));
            offset += matrix.Outputs;
        }

        return new(outputs, inputs, weights, bias, padded);
    }

    /// <summary>Rounds a number of outputs up to a whole number of vectors.</summary>
    /// <param name="outputs">The number of outputs.</param>
    /// <returns>The padded length.</returns>
    internal static int PadOutputs(int outputs)
    {
        var width = Vector<float>.Count;
        return (outputs + width - 1) / width * width;
    }

    /// <summary>Reads the number of rows and columns of a stored array.</summary>
    /// <param name="reader">The reader.</param>
    /// <returns>The size.</returns>
    /// <exception cref="InvalidDataException">The size is invalid or the data ends first.</exception>
    internal static MatrixSize ReadSize(ref ModelReader reader)
    {
        var rows = reader.ReadInt32();
        var columns = reader.ReadInt32();
        if ((uint)rows > MaxDimension || (uint)columns > MaxDimension || columns == 0)
        {
            throw new InvalidDataException("The recognition model has a weight matrix of an invalid size.");
        }

        return new(rows, columns);
    }

    /// <summary>Reads a matrix stored as 8 bit integers and a scale for each row.</summary>
    /// <param name="reader">The reader.</param>
    /// <param name="scaled">Whether the scales are stored as the current format does, as 64 bit floats.</param>
    /// <returns>The matrix, widened to floats.</returns>
    /// <exception cref="InvalidDataException">The data is damaged.</exception>
    internal static WeightMatrix ReadIntegers(ref ModelReader reader, bool scaled)
    {
        var (rows, columns) = ReadSize(ref reader);
        _ = reader.ReadSByte();
        var integers = reader.ReadBytes(checked(rows * columns));
        var scaleCount = reader.ReadUInt32();
        if (scaleCount < rows)
        {
            throw new InvalidDataException("The recognition model has too few weight scales.");
        }

        var scales = new float[rows];
        for (var i = 0; i < scaleCount; i++)
        {
            var scale = scaled ? (float)reader.ReadDouble() : reader.ReadSingle() * IntegerRange;
            if (i < rows)
            {
                scales[i] = scale;
            }
        }

        var weights = new float[rows * columns];
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                var index = (row * columns) + column;
                weights[index] = (sbyte)integers[index] * scales[row];
            }
        }

        return WeightMatrix.FromRows(rows, columns, weights);
    }
}
