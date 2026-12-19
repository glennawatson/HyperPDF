// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers.Binary;

namespace HyperPdf.Core.Text.Fonts;

/// <summary>Reads the headers of a font file and of a collection.</summary>
internal static class SfntHeaders
{
    /// <summary>The offset of the table count in the offset table.</summary>
    private const int CountOffset = 4;

    /// <summary>The offset of the face count in a collection header.</summary>
    private const int FaceCountOffset = 8;

    /// <summary>The offset of the first face offset in a collection header.</summary>
    private const int FaceOffsets = 12;

    /// <summary>The bytes of a 32-bit value.</summary>
    private const int Int32Bytes = 4;

    /// <summary>The most tables a font directory is read with.</summary>
    private const int MaxTables = 512;

    /// <summary>The TrueType outline version.</summary>
    private const uint TrueTypeVersion = 0x00010000;

    /// <summary>The Apple TrueType version, "true".</summary>
    private const uint AppleTrueTypeVersion = 0x74727565;

    /// <summary>The OpenType CFF version, "OTTO".</summary>
    private const uint OpenTypeCffVersion = 0x4F54544F;

    /// <summary>Gets the number of faces in a file: the collection's count, or 1 for a single font.</summary>
    /// <param name="header">At least the first 12 bytes of the file.</param>
    /// <returns>The face count, or 0 when the bytes are not a font.</returns>
    internal static int FaceCount(ReadOnlySpan<byte> header)
    {
        if (header.Length < SfntDirectory.HeaderBytes)
        {
            return 0;
        }

        var version = BinaryPrimitives.ReadUInt32BigEndian(header);
        if (version == SfntTag.Ttcf)
        {
            return (int)Math.Min(BinaryPrimitives.ReadUInt32BigEndian(header[FaceCountOffset..]), MaxTables);
        }

        return IsFontVersion(version) ? 1 : 0;
    }

    /// <summary>Gets where a face's offset table starts.</summary>
    /// <param name="header">The start of the file, holding at least the collection header and its face offsets.</param>
    /// <param name="faceIndex">The face.</param>
    /// <returns>The offset, or -1.</returns>
    internal static long FaceOffset(ReadOnlySpan<byte> header, int faceIndex)
    {
        if (header.Length < SfntDirectory.HeaderBytes)
        {
            return -1;
        }

        if (BinaryPrimitives.ReadUInt32BigEndian(header) != SfntTag.Ttcf)
        {
            return faceIndex == 0 ? 0 : -1;
        }

        var at = FaceOffsets + (faceIndex * Int32Bytes);
        return faceIndex < 0 || at + Int32Bytes > header.Length ? -1 : BinaryPrimitives.ReadUInt32BigEndian(header[at..]);
    }

    /// <summary>Gets the bytes a face's directory takes, from its table count.</summary>
    /// <param name="offsetTable">At least the first 12 bytes of the face's offset table.</param>
    /// <returns>The bytes, or 0 when it is not a font.</returns>
    internal static int DirectoryBytes(ReadOnlySpan<byte> offsetTable)
    {
        if (offsetTable.Length < SfntDirectory.HeaderBytes || !IsFontVersion(BinaryPrimitives.ReadUInt32BigEndian(offsetTable)))
        {
            return 0;
        }

        var count = BinaryPrimitives.ReadUInt16BigEndian(offsetTable[CountOffset..]);
        return count > MaxTables ? 0 : SfntDirectory.HeaderBytes + (count * SfntDirectory.RecordBytes);
    }

    /// <summary>Determines whether a version number starts a font.</summary>
    /// <param name="version">The version.</param>
    /// <returns><see langword="true"/> for TrueType or OpenType.</returns>
    private static bool IsFontVersion(uint version) => version is TrueTypeVersion or AppleTrueTypeVersion or OpenTypeCffVersion;
}
