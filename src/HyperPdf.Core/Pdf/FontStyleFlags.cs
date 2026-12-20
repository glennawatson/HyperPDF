// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Engine;

/// <summary>Reads a font's style from its flags and name.</summary>
internal static class FontStyleFlags
{
    /// <summary>Tells whether a style name names a bold face.</summary>
    /// <param name="style">The style name, such as "Bold Oblique".</param>
    /// <returns><see langword="true"/> when it does.</returns>
    internal static bool IsBold(string style) => style.Contains("Bold", StringComparison.OrdinalIgnoreCase) || style.Contains("Black", StringComparison.OrdinalIgnoreCase);

    /// <summary>Tells whether a style name names a slanted face.</summary>
    /// <param name="style">The style name.</param>
    /// <returns><see langword="true"/> when it does.</returns>
    internal static bool IsItalic(string style) => style.Contains("Italic", StringComparison.OrdinalIgnoreCase) || style.Contains("Oblique", StringComparison.OrdinalIgnoreCase);
}
