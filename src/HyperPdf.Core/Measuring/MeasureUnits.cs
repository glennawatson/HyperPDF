// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Core.Measuring;

/// <summary>The units a measuring scale is written in, and how long each is.</summary>
internal static class MeasureUnits
{
    /// <summary>PDF points in an inch.</summary>
    private const double PointsPerInch = 72;

    /// <summary>Each unit's size in inches.</summary>
    private static readonly Dictionary<string, UnitFactor> Units = new(StringComparer.OrdinalIgnoreCase)
    {
        ["pt"] = new("pt", 1 / PointsPerInch),
        ["mm"] = new("mm", 1 / 25.4),
        ["cm"] = new("cm", 1 / 2.54),
        ["m"] = new("m", 100 / 2.54),
        ["km"] = new("km", 100_000 / 2.54),
        ["in"] = new("in", 1),
        ["ft"] = new("ft", 12),
        ["yd"] = new("yd", 36),
        ["mi"] = new("mi", 63_360),
    };

    /// <summary>Gets the points in a unit.</summary>
    /// <param name="unit">The unit, which must be a known one.</param>
    /// <returns>The length in PDF points.</returns>
    internal static double PointsIn(string unit) => Units[unit].Inches * PointsPerInch;

    /// <summary>Finds a unit by how someone typed it.</summary>
    /// <param name="typed">What was typed.</param>
    /// <returns>The unit as the table spells it, or an empty string when it is not known.</returns>
    internal static string Find(ReadOnlySpan<char> typed) =>
        Units.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(typed, out var unit) ? unit.Name : string.Empty;

    /// <summary>A known unit's spelling and size in inches.</summary>
    /// <param name="Name">The canonical spelling.</param>
    /// <param name="Inches">The length in inches.</param>
    private readonly record struct UnitFactor(string Name, double Inches);
}
