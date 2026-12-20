// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Ocr.Lstm;

/// <summary>Finds and fills what a convolution reads past the edge of a picture.</summary>
internal static class ConvolvePadding
{
    /// <summary>The number of blocks of neighbours a reach covers: one each side of the centre, and the centre.</summary>
    private const int SidesAndCentre = 2;

    /// <summary>Gets the number of steps a reach covers along its axis.</summary>
    /// <param name="reach">The distance to the neighbours on each side.</param>
    /// <returns>The number of steps.</returns>
    internal static int Extent(int reach) => (SidesAndCentre * reach) + 1;

    /// <summary>Fills values with noise.</summary>
    /// <param name="values">The values.</param>
    /// <param name="random">The generator.</param>
    internal static void Randomize(Span<float> values, LehmerRandom random)
    {
        for (var i = 0; i < values.Length; i++)
        {
            values[i] = random.NextSigned();
        }
    }
}
