// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Geometry;

namespace HyperPdf.Core.Annotations;

/// <summary>Smooths the strokes of a drawn signature and measures them.</summary>
internal static class StrokeSmoothing
{
    /// <summary>Smooths each stroke into one run of points.</summary>
    /// <param name="points">The samples, stroke after stroke.</param>
    /// <param name="strokeLengths">The number of samples in each stroke.</param>
    /// <param name="smoothed">Receives the smoothed strokes one after another.</param>
    /// <param name="lengths">Receives the number of points in each smoothed stroke, leaving out empty strokes.</param>
    internal static void SmoothStrokes(ReadOnlySpan<PagePoint> points, ReadOnlySpan<int> strokeLengths, Span<PagePoint> smoothed, int[] lengths)
    {
        var source = 0;
        var target = 0;
        var stroke = 0;
        foreach (var length in strokeLengths)
        {
            if (length == 0)
            {
                continue;
            }

            var written = SmoothStroke(points.Slice(source, length), smoothed[target..]);
            lengths[stroke] = written;
            stroke++;
            source += length;
            target += written;
        }
    }

    /// <summary>Adds up stroke lengths.</summary>
    /// <param name="lengths">The lengths.</param>
    /// <returns>The total.</returns>
    internal static int SumOf(ReadOnlySpan<int> lengths)
    {
        var total = 0;
        foreach (var length in lengths)
        {
            if (length < 0)
            {
                return -1;
            }

            total = checked(total + length);
        }

        return total;
    }

    /// <summary>Finds the rectangle around every point.</summary>
    /// <param name="points">The points; not empty.</param>
    /// <returns>The rectangle.</returns>
    internal static PageRect Bounds(ReadOnlySpan<PagePoint> points)
    {
        var left = float.MaxValue;
        var top = float.MaxValue;
        var right = float.MinValue;
        var bottom = float.MinValue;
        foreach (var point in points)
        {
            left = Math.Min(left, point.X);
            top = Math.Min(top, point.Y);
            right = Math.Max(right, point.X);
            bottom = Math.Max(bottom, point.Y);
        }

        return PageRect.FromEdges(left, top, right, bottom);
    }

    /// <summary>Smooths one stroke, doubling a single tap so it still draws.</summary>
    /// <param name="stroke">The samples.</param>
    /// <param name="destination">Where the smoothed points go.</param>
    /// <returns>The points written.</returns>
    private static int SmoothStroke(ReadOnlySpan<PagePoint> stroke, Span<PagePoint> destination)
    {
        if (stroke.Length == 1)
        {
            destination[0] = stroke[0];
            destination[1] = stroke[0];
            return SignatureMark.Coordinates;
        }

        SignatureStrokes.Smooth(stroke, destination);
        return SignatureStrokes.SmoothedLength(stroke.Length);
    }
}
