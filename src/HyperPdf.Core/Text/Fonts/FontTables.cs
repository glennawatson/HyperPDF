// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers.Binary;

namespace HyperPdf.Core.Text.Fonts;

/// <summary>Reads the widths and the kerning of a font file.</summary>
internal static class FontTables
{
    /// <summary>The offset of the metric count in the horizontal header.</summary>
    private const int HheaMetricCount = 34;

    /// <summary>The bytes of one long horizontal metric.</summary>
    private const int MetricBytes = 4;

    /// <summary>The bytes of the kerning table header.</summary>
    private const int KernHeaderBytes = 4;

    /// <summary>The bytes of a kerning subtable header.</summary>
    private const int KernSubtableBytes = 6;

    /// <summary>The bytes before a format 0 subtable's pairs.</summary>
    private const int KernPairsOffset = 14;

    /// <summary>The bytes of one kerning pair.</summary>
    private const int KernPairBytes = 6;

    /// <summary>The offset of a subtable's length.</summary>
    private const int KernLength = 2;

    /// <summary>The offset of a subtable's coverage.</summary>
    private const int KernCoverage = 4;

    /// <summary>The offset of a format 0 subtable's pair count.</summary>
    private const int KernPairCount = 6;

    /// <summary>The offset of a pair's value.</summary>
    private const int KernValue = 4;

    /// <summary>The horizontal bit of a kerning subtable's coverage.</summary>
    private const int KernHorizontal = 1;

    /// <summary>The coverage bits other than the format that a plain horizontal kerning subtable leaves clear.</summary>
    private const int KernOtherFlags = 0x0E;

    /// <summary>The bits of a kerning subtable's format in its coverage.</summary>
    private const int KernFormatShift = 8;

    /// <summary>The bytes of a 16-bit value.</summary>
    private const int Int16Bytes = 2;

    /// <summary>Reads every glyph's advance, repeating the last for glyphs past the long metrics.</summary>
    /// <param name="hmtx">The metrics table.</param>
    /// <param name="hhea">The horizontal header.</param>
    /// <param name="glyphs">The glyph count.</param>
    /// <returns>The advances.</returns>
    internal static ushort[] ReadAdvances(ReadOnlySpan<byte> hmtx, ReadOnlySpan<byte> hhea, int glyphs)
    {
        var advances = new ushort[glyphs];
        var metrics = hhea.Length >= FontProgram.HheaBytes ? Math.Min(BinaryPrimitives.ReadUInt16BigEndian(hhea[HheaMetricCount..]), hmtx.Length / MetricBytes) : 0;
        ushort last = 0;
        for (var glyph = 0; glyph < glyphs; glyph++)
        {
            if (glyph < metrics)
            {
                last = BinaryPrimitives.ReadUInt16BigEndian(hmtx[(glyph * MetricBytes)..]);
            }

            advances[glyph] = last;
        }

        return advances;
    }

    /// <summary>Reads the horizontal pairs of a version 0 kerning table.</summary>
    /// <param name="kern">The table.</param>
    /// <returns>The pairs.</returns>
    internal static Dictionary<uint, short> ReadKerning(ReadOnlySpan<byte> kern)
    {
        var pairs = new Dictionary<uint, short>();
        if (kern.Length < KernHeaderBytes || BinaryPrimitives.ReadUInt16BigEndian(kern) != 0)
        {
            return pairs;
        }

        var tables = BinaryPrimitives.ReadUInt16BigEndian(kern[Int16Bytes..]);
        var at = KernHeaderBytes;
        for (var i = 0; i < tables && at + KernSubtableBytes <= kern.Length; i++)
        {
            var length = BinaryPrimitives.ReadUInt16BigEndian(kern[(at + KernLength)..]);
            var coverage = BinaryPrimitives.ReadUInt16BigEndian(kern[(at + KernCoverage)..]);
            if ((coverage & KernHorizontal) != 0 && (coverage & KernOtherFlags) == 0 && coverage >> KernFormatShift == 0)
            {
                ReadPairs(kern[at..], pairs);
            }

            at += Math.Max((int)length, KernSubtableBytes);
        }

        return pairs;
    }

    /// <summary>Reads the pairs of a format 0 kerning subtable.</summary>
    /// <param name="subtable">The subtable.</param>
    /// <param name="pairs">Receives the pairs.</param>
    private static void ReadPairs(ReadOnlySpan<byte> subtable, Dictionary<uint, short> pairs)
    {
        if (subtable.Length < KernPairsOffset)
        {
            return;
        }

        var count = BinaryPrimitives.ReadUInt16BigEndian(subtable[KernPairCount..]);
        for (var p = 0; p < count && KernPairsOffset + ((p + 1) * KernPairBytes) <= subtable.Length; p++)
        {
            var pair = subtable.Slice(KernPairsOffset + (p * KernPairBytes), KernPairBytes);
            var key = ((uint)BinaryPrimitives.ReadUInt16BigEndian(pair) << FontProgram.GlyphBits) | BinaryPrimitives.ReadUInt16BigEndian(pair[Int16Bytes..]);
            pairs[key] = BinaryPrimitives.ReadInt16BigEndian(pair[KernValue..]);
        }
    }
}
