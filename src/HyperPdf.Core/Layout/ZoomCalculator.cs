// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace HyperPdf.Core.Layout;

/// <summary>Steps through the preset zooms.</summary>
public static class ZoomCalculator
{
    /// <summary>The smallest zoom factor.</summary>
    public static readonly double MinZoom = 0.05;

    /// <summary>The largest zoom factor.</summary>
    public static readonly double MaxZoom = 64.0;

    /// <summary>Tolerance when comparing zoom factors.</summary>
    private const double Epsilon = 0.001;

    /// <summary>The preset zoom factors the zoom in and out commands step through.</summary>
    private static readonly double[] Steps = [0.1, 0.25, 0.333, 0.5, 0.667, 0.75, 0.9, 1.0, 1.1, 1.25, 1.5, 1.75, 2.0, 2.5, 3.0, 4.0, 6.0, 8.0, 12.0, 16.0, 24.0, 32.0, 48.0, 64.0];

    /// <summary>Gets the next larger preset zoom.</summary>
    /// <param name="zoom">The current zoom.</param>
    /// <returns>The larger zoom.</returns>
    public static double ZoomIn(double zoom)
    {
        foreach (var step in Steps)
        {
            if (step > zoom + Epsilon)
            {
                return step;
            }
        }

        return MaxZoom;
    }

    /// <summary>Gets the next smaller preset zoom.</summary>
    /// <param name="zoom">The current zoom.</param>
    /// <returns>The smaller zoom.</returns>
    public static double ZoomOut(double zoom)
    {
        for (var i = Steps.Length - 1; i >= 0; i--)
        {
            if (Steps[i] < zoom - Epsilon)
            {
                return Steps[i];
            }
        }

        return MinZoom;
    }

    /// <summary>Clamps a zoom factor to the supported range.</summary>
    /// <param name="zoom">The zoom.</param>
    /// <returns>The clamped zoom.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double Clamp(double zoom) => Math.Clamp(zoom, MinZoom, MaxZoom);
}
