// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers.Binary;

namespace HyperPdf.Core.Text.Fonts;

/// <summary>Reads a font's character map tables.</summary>
internal static class CharacterMapTables
{
    /// <summary>The Unicode platform.</summary>
    private const int UnicodePlatform = 0;

    /// <summary>The rank of a full Unicode map, the best.</summary>
    private const int RankFull = 0;

    /// <summary>The rank of a Unicode segment map.</summary>
    private const int RankSegment = 1;

    /// <summary>The rank of a symbol map.</summary>
    private const int RankSymbol = 2;

    /// <summary>Ranks a subtable; lower is better.</summary>
    /// <param name="platform">The platform.</param>
    /// <param name="format">The format.</param>
    /// <param name="symbol">Whether it is a symbol map.</param>
    /// <returns>The rank.</returns>
    internal static int Rank(int platform, int format, bool symbol) => format switch
    {
        _ when platform is not (UnicodePlatform or CharacterMap.WindowsPlatform) => CharacterMap.RankNone,
        CharacterMap.GroupFormat => RankFull,
        CharacterMap.SegmentFormat when symbol => RankSymbol,
        CharacterMap.SegmentFormat => RankSegment,
        _ => CharacterMap.RankNone,
    };

    /// <summary>Reads a glyph from the segment holding a character.</summary>
    /// <param name="table">The subtable.</param>
    /// <param name="segment">The segment.</param>
    /// <param name="codePoint">The character.</param>
    /// <param name="arrays">Where the start codes, deltas and range offsets start.</param>
    /// <returns>The glyph.</returns>
    internal static ushort SegmentGlyph(ReadOnlySpan<byte> table, int segment, int codePoint, (int Starts, int Deltas, int Ranges) arrays)
    {
        var start = BinaryPrimitives.ReadUInt16BigEndian(table[(arrays.Starts + (segment * CharacterMap.Int16Bytes))..]);
        if (codePoint < start)
        {
            return 0;
        }

        var delta = BinaryPrimitives.ReadInt16BigEndian(table[(arrays.Deltas + (segment * CharacterMap.Int16Bytes))..]);
        var rangeAt = arrays.Ranges + (segment * CharacterMap.Int16Bytes);
        var range = BinaryPrimitives.ReadUInt16BigEndian(table[rangeAt..]);
        if (range == 0)
        {
            return (ushort)(codePoint + delta);
        }

        var glyphAt = rangeAt + range + ((codePoint - start) * CharacterMap.Int16Bytes);
        if (glyphAt + CharacterMap.Int16Bytes > table.Length)
        {
            return 0;
        }

        var glyph = BinaryPrimitives.ReadUInt16BigEndian(table[glyphAt..]);
        return glyph == 0 ? (ushort)0 : (ushort)(glyph + delta);
    }
}
