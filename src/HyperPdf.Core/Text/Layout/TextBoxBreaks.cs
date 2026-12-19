// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Core.Text.Layout;

/// <summary>Finds where the lines of a text box break.</summary>
internal static class TextBoxBreaks
{
    /// <summary>The first code point of the CJK radicals, where any character may start a line.</summary>
    private const int CjkStart = 0x2E80;

    /// <summary>The last code point of the CJK compatibility ideographs.</summary>
    private const int CjkEnd = 0xFAFF;

    /// <summary>The length of a carriage return and line feed.</summary>
    private const int CrLfLength = 2;

    /// <summary>
    /// Gets how far below the box's top the first baseline sits, in points. Each line is a box of the line height with
    /// the font's extent centred in it, as in CSS.
    /// </summary>
    /// <param name="format">How the text looks.</param>
    /// <param name="shaper">The font's shaper.</param>
    /// <returns>The baseline's depth.</returns>
    internal static float FirstBaseline(TextFormat format, ITextShaper shaper)
    {
        ArgumentNullException.ThrowIfNull(format);
        ArgumentNullException.ThrowIfNull(shaper);
        var size = format.FontSize;
        return (((size * format.LineSpacing) - ((shaper.Ascent - shaper.Descent) * size)) * TextBoxLayout.Half) + (shaper.Ascent * size);
    }

    /// <summary>Determines whether a line may break before or after a character anywhere, as in Chinese and Japanese.</summary>
    /// <param name="c">The character.</param>
    /// <returns><see langword="true"/> for CJK characters.</returns>
    internal static bool BreaksAnywhere(char c) => c is >= (char)CjkStart and <= (char)CjkEnd;

    /// <summary>Gets the length of the line break at an index: two for a carriage return and line feed.</summary>
    /// <param name="text">The text.</param>
    /// <param name="at">The break's first character.</param>
    /// <returns>The break's length.</returns>
    internal static int BreakLength(ReadOnlySpan<char> text, int at) => text[at..].StartsWith("\r\n") ? CrLfLength : 1;
}
