// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Numerics;

namespace HyperPdf.Ocr;

/// <summary>Picks the sizes of recognition buffers.</summary>
internal static class ScratchSizes
{
    /// <summary>Rounds a length up to a power of two, so arrays of nearly the same length are interchangeable.</summary>
    /// <param name="length">The length.</param>
    /// <returns>The rounded length, at least 1.</returns>
    internal static int RoundUp(int length) => length <= 1 ? 1 : (int)BitOperations.RoundUpToPowerOf2((uint)length);
}
