// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Core.Reading;

/// <summary>Grows the buffers reading order uses.</summary>
internal static class ReadingBuffers
{
    /// <summary>How many times larger an array grows when it is full.</summary>
    private const int GrowthFactor = 2;

    /// <summary>Grows an array to hold at least a number of items, keeping what it holds.</summary>
    /// <typeparam name="T">The item type.</typeparam>
    /// <param name="array">The array; replaced when it is too small.</param>
    /// <param name="needed">The items needed.</param>
    internal static void Grow<T>(ref T[] array, int needed)
    {
        if (array.Length >= needed)
        {
            return;
        }

        var larger = new T[Math.Max(needed, array.Length * GrowthFactor)];
        array.AsSpan().CopyTo(larger);
        array = larger;
    }
}
