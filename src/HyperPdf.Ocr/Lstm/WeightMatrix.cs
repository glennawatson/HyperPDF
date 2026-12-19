// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace HyperPdf.Ocr.Lstm;

/// <summary>
/// The weights of one layer: a weight from every input to every output, and a bias for each output. They are stored a row
/// for each input (the order <see cref="MatrixKernels"/> reads them in) and widened to 32 bit floats once, on load.
/// </summary>
[DebuggerDisplay("WeightMatrix: {Outputs} outputs, {Inputs} inputs")]
public sealed class WeightMatrix
{
    /// <summary>The mode bit saying the weights are stored as 8 bit integers with a scale for each row.</summary>
    private const byte IntegerFlag = 1;

    /// <summary>The mode bit saying the weights are 64 bit floats rather than the older 32 bit floats.</summary>
    private const byte DoubleFlag = 128;

    /// <summary>Initializes a new instance of the <see cref="WeightMatrix"/> class.</summary>
    /// <param name="outputs">The number of outputs.</param>
    /// <param name="inputs">The number of inputs.</param>
    /// <param name="weights">The weights, a row of <paramref name="paddedOutputs"/> for each input.</param>
    /// <param name="bias">The bias of each output, <paramref name="paddedOutputs"/> long.</param>
    /// <param name="paddedOutputs">The length of a row, a whole number of vectors.</param>
    internal WeightMatrix(int outputs, int inputs, float[] weights, float[] bias, int paddedOutputs)
    {
        Outputs = outputs;
        Inputs = inputs;
        Weights = weights;
        Bias = bias;
        PaddedOutputs = paddedOutputs;
    }

    /// <summary>Gets the number of outputs.</summary>
    public int Outputs { get; }

    /// <summary>Gets the number of inputs.</summary>
    public int Inputs { get; }

    /// <summary>Gets the length a step of outputs must have when it is multiplied: the outputs rounded up to whole vectors.</summary>
    public int PaddedOutputs { get; }

    /// <summary>Gets the weights, a row of <see cref="PaddedOutputs"/> for each input.</summary>
    internal float[] Weights { get; }

    /// <summary>Gets the bias of each output, <see cref="PaddedOutputs"/> long.</summary>
    internal float[] Bias { get; }

    /// <summary>Reads a matrix.</summary>
    /// <param name="reader">The reader, placed at the matrix's mode byte.</param>
    /// <returns>The matrix.</returns>
    /// <exception cref="InvalidDataException">The data is damaged.</exception>
    public static WeightMatrix Read(ref ModelReader reader)
    {
        var mode = reader.ReadByte();
        var integer = (mode & IntegerFlag) != 0;
        var wide = (mode & DoubleFlag) != 0;
        if (integer)
        {
            return WeightReading.ReadIntegers(ref reader, wide);
        }

        var (rows, columns) = WeightReading.ReadSize(ref reader);
        var weights = new float[checked(rows * columns)];
        if (wide)
        {
            _ = reader.ReadDouble();
            reader.ReadDoublesAsSingles(weights);
        }
        else
        {
            _ = reader.ReadSingle();
            reader.ReadSingles(weights);
        }

        return FromRows(rows, columns, weights);
    }

    /// <summary>Sets every step of outputs to the biases, ready for products to be added.</summary>
    /// <param name="output">The output steps.</param>
    /// <param name="outputStride">The distance between the starts of two steps, at least <see cref="PaddedOutputs"/>.</param>
    /// <param name="steps">The number of steps.</param>
    public void FillBias(Span<float> output, int outputStride, int steps)
    {
        for (var step = 0; step < steps; step++)
        {
            Bias.CopyTo(output.Slice(step * outputStride, PaddedOutputs));
        }
    }

    /// <summary>Multiplies a batch of input steps by some of the inputs' weights, replacing or adding to the outputs.</summary>
    /// <param name="input">The input steps.</param>
    /// <param name="inputStride">The distance between the starts of two input steps.</param>
    /// <param name="output">The output steps.</param>
    /// <param name="outputStride">The distance between the starts of two output steps, at least <see cref="PaddedOutputs"/>.</param>
    /// <param name="range">The steps and inputs to multiply.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Multiply(ReadOnlySpan<float> input, int inputStride, Span<float> output, int outputStride, MultiplyRange range) =>
        MatrixKernels.Multiply(Weights, PaddedOutputs, input, inputStride, output, outputStride, range);

    /// <summary>Computes <c>v = W·u + bias</c> for one step.</summary>
    /// <param name="input">The inputs, <see cref="Inputs"/> long.</param>
    /// <param name="output">Receives the outputs, <see cref="Outputs"/> long.</param>
    public void MultiplyAdd(ReadOnlySpan<float> input, Span<float> output)
    {
        var padded = new float[PaddedOutputs];
        FillBias(padded, PaddedOutputs, 1);
        Multiply(input, Inputs, padded, PaddedOutputs, new(1, 0, Inputs, true));
        padded.AsSpan(0, Outputs).CopyTo(output);
    }

    /// <summary>Builds a matrix from weights stored a row for each output, each row ending in its bias.</summary>
    /// <param name="rows">The number of outputs.</param>
    /// <param name="columns">The length of a row: the inputs and the bias.</param>
    /// <param name="stored">The weights as stored.</param>
    /// <returns>The matrix.</returns>
    internal static WeightMatrix FromRows(int rows, int columns, float[] stored)
    {
        var inputs = columns - 1;
        var padded = WeightReading.PadOutputs(rows);
        var weights = new float[inputs * padded];
        var bias = new float[padded];
        for (var row = 0; row < rows; row++)
        {
            for (var k = 0; k < inputs; k++)
            {
                weights[(k * padded) + row] = stored[(row * columns) + k];
            }

            bias[row] = stored[(row * columns) + inputs];
        }

        return new(rows, inputs, weights, bias, padded);
    }
}
