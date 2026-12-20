// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Globalization;

namespace HyperPdf.Core.Measuring;

/// <summary>Reads the numbers and lengths of a measuring scale someone types.</summary>
internal static class MeasureScaleParsing
{
    /// <summary>The characters of a number read on the stack.</summary>
    private const int StackNumberChars = 64;

    /// <summary>Reads a number written with a full stop or a comma as the decimal mark.</summary>
    /// <param name="text">The text.</param>
    /// <param name="value">The number.</param>
    /// <returns><see langword="true"/> when it is a positive number.</returns>
    internal static bool TryNumber(ReadOnlySpan<char> text, out double value)
    {
        var trimmed = text.Trim();
        char[]? rented = null;
        var digits = trimmed.Length <= StackNumberChars ? stackalloc char[StackNumberChars] : (rented = ArrayPool<char>.Shared.Rent(trimmed.Length));
        try
        {
            trimmed.Replace(digits, ',', '.');
            return double.TryParse(digits[..trimmed.Length], NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value > 0;
        }
        finally
        {
            if (rented is not null)
            {
                ArrayPool<char>.Shared.Return(rented);
            }
        }
    }

    /// <summary>Reads a length with its unit, such as "2 m" or "1in".</summary>
    /// <param name="text">The text.</param>
    /// <param name="value">The number.</param>
    /// <param name="unit">The unit, spelled as the table of units spells it.</param>
    /// <returns><see langword="true"/> when it is a positive length in a known unit.</returns>
    internal static bool TryLength(ReadOnlySpan<char> text, out double value, out string unit)
    {
        var trimmed = text.Trim();
        var split = 0;
        while (split < trimmed.Length && (char.IsAsciiDigit(trimmed[split]) || trimmed[split] is '.' or ','))
        {
            split++;
        }

        unit = MeasureUnits.Find(trimmed[split..].Trim());
        return TryNumber(trimmed[..split], out value) && unit.Length > 0;
    }
}
