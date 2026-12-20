// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Numerics;
using System.Runtime.InteropServices;

namespace HyperPdf.Ocr.Lstm;

/// <summary>Moves an LSTM layer on by one step.</summary>
internal static class LstmSteps
{
    /// <summary>The place of the cell input among the gates.</summary>
    private const int CellInputGate = 0;

    /// <summary>The place of the input gate among the gates.</summary>
    private const int InputGate = 1;

    /// <summary>The place of the forget gate among the gates.</summary>
    private const int ForgetGate = 2;

    /// <summary>The place of the output gate among the gates.</summary>
    private const int OutputGate = 3;

    /// <summary>The limit the cell state is held within.</summary>
    private const float StateClip = 100F;

    /// <summary>Moves the cell state and output on by one step.</summary>
    /// <param name="state">The cell state, updated in place.</param>
    /// <param name="gates">The four gates' sums, one after another.</param>
    /// <param name="output">Receives the output.</param>
    internal static void Advance(Span<float> state, ReadOnlySpan<float> gates, Span<float> output)
    {
        var size = state.Length;
        var width = Vector<float>.Count;
        var done = 0;
        if (size >= width)
        {
            var count = size / width;
            var cells = MemoryMarshal.Cast<float, Vector<float>>(state[..(count * width)]);
            var results = MemoryMarshal.Cast<float, Vector<float>>(output[..(count * width)]);
            var cellInput = MemoryMarshal.Cast<float, Vector<float>>(gates.Slice(CellInputGate * size, count * width));
            var inputGate = MemoryMarshal.Cast<float, Vector<float>>(gates.Slice(InputGate * size, count * width));
            var forget = MemoryMarshal.Cast<float, Vector<float>>(gates.Slice(ForgetGate * size, count * width));
            var show = MemoryMarshal.Cast<float, Vector<float>>(gates.Slice(OutputGate * size, count * width));
            var limit = new Vector<float>(StateClip);
            for (var v = 0; v < count; v++)
            {
                var next = (cells[v] * Activations.Logistic(forget[v])) + (Activations.Tanh(cellInput[v]) * Activations.Logistic(inputGate[v]));
                cells[v] = Vector.Min(Vector.Max(next, -limit), limit);
                results[v] = Activations.Tanh(cells[v]) * Activations.Logistic(show[v]);
            }

            done = count * width;
        }

        for (var i = done; i < size; i++)
        {
            var next = (state[i] * Activations.Logistic(gates[(ForgetGate * size) + i])) + (Activations.Tanh(gates[(CellInputGate * size) + i]) * Activations.Logistic(gates[(InputGate * size) + i]));
            state[i] = Math.Clamp(next, -StateClip, StateClip);
            output[i] = Activations.Tanh(state[i]) * Activations.Logistic(gates[(OutputGate * size) + i]);
        }
    }
}
