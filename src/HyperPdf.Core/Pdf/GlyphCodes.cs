// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Engine;

/// <summary>Writes glyph codes into page content.</summary>
internal static class GlyphCodes
{
    /// <summary>Writes a built in font's code for a glyph.</summary>
    /// <param name="glyph">The laid out glyph.</param>
    /// <param name="destination">At least one byte.</param>
    /// <returns>The number of bytes written.</returns>
    internal static int Encode(ushort glyph, Span<byte> destination)
    {
        destination[0] = (byte)glyph;
        return 1;
    }
}
