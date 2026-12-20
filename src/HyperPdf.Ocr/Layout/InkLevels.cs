// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Numerics;

namespace HyperPdf.Ocr.Layout;

/// <summary>Finds the shade that parts ink from paper.</summary>
internal static class InkLevels
{
    /// <summary>The number of pixels counted together.</summary>
    private const int CountLanes = 4;

    /// <summary>The place of the third pixel counted together.</summary>
    private const int ThirdLane = 2;

    /// <summary>The place of the fourth pixel counted together.</summary>
    private const int FourthLane = 3;

    /// <summary>
    /// Counts the pixels at each grey level. Neighbouring pixels are often the same level, so counting them into one
    /// table makes each wait for the last to be stored; four tables count four pixels at once.
    /// </summary>
    /// <param name="grey">The pixels.</param>
    /// <param name="histogram">Receives the count at each level.</param>
    internal static void Count(ReadOnlySpan<byte> grey, Span<int> histogram)
    {
        Span<int> second = stackalloc int[InkMask.Levels];
        Span<int> third = stackalloc int[InkMask.Levels];
        Span<int> fourth = stackalloc int[InkMask.Levels];
        var i = 0;
        for (; i + CountLanes <= grey.Length; i += CountLanes)
        {
            histogram[grey[i]]++;
            second[grey[i + 1]]++;
            third[grey[i + ThirdLane]]++;
            fourth[grey[i + FourthLane]]++;
        }

        for (; i < grey.Length; i++)
        {
            histogram[grey[i]]++;
        }

        for (var level = 0; level < InkMask.Levels; level++)
        {
            histogram[level] += second[level] + third[level] + fourth[level];
        }
    }

    /// <summary>Marks each pixel as ink or paper, a vector of pixels at a time.</summary>
    /// <param name="grey">The pixels.</param>
    /// <param name="mask">Receives 1 for ink and 0 for paper.</param>
    /// <param name="threshold">The highest level of the darker side.</param>
    /// <param name="darkIsInk">Whether the darker side is the ink.</param>
    internal static void Threshold(ReadOnlySpan<byte> grey, Span<byte> mask, byte threshold, bool darkIsInk)
    {
        var width = Vector<byte>.Count;
        var i = 0;
        if (grey.Length >= width)
        {
            var limit = Vector.Create(threshold);
            var one = Vector.Create(InkMask.Ink);
            for (; i + width <= grey.Length; i += width)
            {
                var levels = Vector.Create(grey[i..]);
                var marks = darkIsInk ? Vector.LessThanOrEqual(levels, limit) : Vector.GreaterThan(levels, limit);
                (marks & one).CopyTo(mask[i..]);
            }
        }

        for (; i < grey.Length; i++)
        {
            mask[i] = (grey[i] <= threshold) == darkIsInk ? InkMask.Ink : (byte)0;
        }
    }

    /// <summary>Finds the grey level that best splits a histogram in two, by maximising the variance between the two sides.</summary>
    /// <param name="histogram">The number of pixels at each level.</param>
    /// <param name="total">The number of pixels.</param>
    /// <returns>The highest level of the lower side.</returns>
    internal static int OtsuLevel(ReadOnlySpan<int> histogram, int total)
    {
        double sumAll = 0;
        for (var level = 0; level < histogram.Length; level++)
        {
            sumAll += (double)level * histogram[level];
        }

        double sumBelow = 0;
        var below = 0;
        var best = 0;
        var bestVariance = -1.0;
        for (var level = 0; level < histogram.Length; level++)
        {
            below += histogram[level];
            if (below == 0)
            {
                continue;
            }

            var above = total - below;
            if (above == 0)
            {
                break;
            }

            sumBelow += (double)level * histogram[level];
            var difference = (sumBelow / below) - ((sumAll - sumBelow) / above);
            var variance = (double)below * above * difference * difference;
            if (variance <= bestVariance)
            {
                continue;
            }

            bestVariance = variance;
            best = level;
        }

        return best;
    }
}
