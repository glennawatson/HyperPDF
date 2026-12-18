// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace HyperPdf.Desktop.Views;

/// <summary>Turns the percentages view models report into the shares from 0 to 1 that progress bars and meters show.</summary>
public static class PercentValues
{
    /// <summary>The percent of a whole.</summary>
    private const double Whole = 100;

    /// <summary>Gets a percentage as a share of the whole, held between none and all.</summary>
    /// <param name="percent">The percentage.</param>
    /// <returns>The share, from 0 to 1.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double Fraction(double percent) => Math.Clamp(percent / Whole, 0, 1);
}
