// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Text;
using HyperPdfLibrary.Annotations;

namespace HyperPdf.Engine;

/// <summary>Finds which standard font can write a text.</summary>
internal static class StandardFontCoverage
{
    /// <summary>The index of the Times family.</summary>
    private const int TimesFamily = 1;

    /// <summary>The index of the Courier family.</summary>
    private const int CourierFamily = 2;

    /// <summary>Determines whether the built in fonts have every character of some text, line breaks aside.</summary>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> for Windows Latin text.</returns>
    internal static bool CoversText(string text)
    {
        foreach (var c in text)
        {
            if (c is not ('\r' or '\n') && !AppearanceFontMetrics.TryEncode(c, out _))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Gets a standard family's index: 0 for Helvetica, 1 for Times, 2 for Courier.</summary>
    /// <param name="family">The family.</param>
    /// <returns>The index.</returns>
    internal static int FamilyIndex(string family)
    {
        if (string.Equals(family, StandardFontFamilies.Serif, StringComparison.OrdinalIgnoreCase))
        {
            return TimesFamily;
        }

        return string.Equals(family, StandardFontFamilies.Mono, StringComparison.OrdinalIgnoreCase) ? CourierFamily : 0;
    }
}
