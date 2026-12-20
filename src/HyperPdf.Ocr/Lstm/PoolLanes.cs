// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Numerics;
using System.Runtime.InteropServices;

namespace HyperPdf.Ocr.Lstm;

/// <summary>Finds the largest values, many at a time.</summary>
internal static class PoolLanes
{
    /// <summary>Raises each value to at least the matching value of another run.</summary>
    /// <param name="values">The values to raise.</param>
    /// <param name="other">The values to compare with.</param>
    internal static void Max(Span<float> values, ReadOnlySpan<float> other)
    {
        var width = Vector<float>.Count;
        var i = 0;
        if (values.Length >= width)
        {
            var left = MemoryMarshal.Cast<float, Vector<float>>(values);
            var right = MemoryMarshal.Cast<float, Vector<float>>(other);
            for (var v = 0; v < left.Length; v++)
            {
                left[v] = Vector.Max(left[v], right[v]);
            }

            i = left.Length * width;
        }

        for (; i < values.Length; i++)
        {
            values[i] = Math.Max(values[i], other[i]);
        }
    }
}
