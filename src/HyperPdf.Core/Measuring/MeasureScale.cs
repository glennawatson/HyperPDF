// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;

namespace HyperPdf.Core.Measuring;

/// <summary>
/// How lengths on the page relate to the real world, written the way drawings state it: "1 cm = 2 m". The default
/// measures the page itself, at true size.
/// </summary>
/// <param name="PaperLength">The length on paper.</param>
/// <param name="PaperUnit">The unit of the length on paper, such as mm, cm, in or pt.</param>
/// <param name="RealLength">The length it stands for.</param>
/// <param name="RealUnit">The unit of the real length, such as mm, m, km, in, ft or mi.</param>
[DebuggerDisplay("MeasureScale: {ToString()}")]
public readonly record struct MeasureScale(double PaperLength, string PaperUnit, double RealLength, string RealUnit)
{
    /// <summary>Gets true size in millimetres.</summary>
    public static MeasureScale Metric => new(1, "mm", 1, "mm");

    /// <summary>Gets true size in inches.</summary>
    public static MeasureScale Imperial => new(1, "in", 1, "in");

    /// <summary>
    /// Gets the real length one PDF point stands for, in <see cref="RealUnit"/>: a point is 1/72 inch on paper,
    /// converted to the paper unit, then scaled by the drawing's ratio.
    /// </summary>
    public double RealPerPoint => 1 / MeasureUnits.PointsIn(PaperUnit) * (RealLength / PaperLength);

    /// <summary>Reads a scale written as "1 cm = 2 m", "1:100" (same unit both sides, millimetres) or "1 in = 10 ft".</summary>
    /// <param name="text">The text.</param>
    /// <param name="scale">The scale.</param>
    /// <returns><see langword="true"/> when the text is a scale.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public static bool TryParse(string? text, out MeasureScale scale) => TryParse(text.AsSpan(), out scale);

    /// <summary>Reads a scale written as "1 cm = 2 m", "1:100" (same unit both sides, millimetres) or "1 in = 10 ft".</summary>
    /// <param name="text">The text.</param>
    /// <param name="scale">The scale.</param>
    /// <returns><see langword="true"/> when the text is a scale.</returns>
    public static bool TryParse(ReadOnlySpan<char> text, out MeasureScale scale)
    {
        scale = default;
        if (text.IsWhiteSpace())
        {
            return false;
        }

        // Exactly one colon splits a ratio such as 1:100.
        var colon = text.IndexOf(':');
        if (colon >= 0
            && text[(colon + 1)..].IndexOf(':') < 0
            && MeasureScaleParsing.TryNumber(text[..colon], out var paperRatio)
            && MeasureScaleParsing.TryNumber(text[(colon + 1)..], out var realRatio))
        {
            scale = new(paperRatio, "mm", realRatio, "mm");
            return true;
        }

        var equals = text.IndexOf('=');
        if (equals < 0
            || text[(equals + 1)..].IndexOf('=') >= 0
            || !MeasureScaleParsing.TryLength(text[..equals], out var paper, out var paperUnit)
            || !MeasureScaleParsing.TryLength(text[(equals + 1)..], out var real, out var realUnit))
        {
            return false;
        }

        scale = new(paper, paperUnit, real, realUnit);
        return true;
    }

    /// <summary>Converts a length in PDF points to the real unit.</summary>
    /// <param name="points">The length in points.</param>
    /// <returns>The real length.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public double ToReal(double points) => points * RealPerPoint;

    /// <inheritdoc/>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{PaperLength:0.###} {PaperUnit} = {RealLength:0.###} {RealUnit}");
}
