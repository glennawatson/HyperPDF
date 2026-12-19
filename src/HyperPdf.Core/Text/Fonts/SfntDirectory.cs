// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers.Binary;
using System.Diagnostics;

namespace HyperPdf.Core.Text.Fonts;

/// <summary>
/// The table directory of one font in a TrueType or OpenType file, or one face of a collection. Offsets are from the
/// start of the file, so tables are read from the same bytes whichever face they belong to.
/// </summary>
[DebuggerDisplay("SfntDirectory: {Count} tables")]
internal sealed class SfntDirectory
{
    /// <summary>The bytes of the offset table before the table records.</summary>
    internal const int HeaderBytes = 12;

    /// <summary>The bytes of one table record.</summary>
    internal const int RecordBytes = 16;

    /// <summary>The offset of a table's offset in its record.</summary>
    private const int RecordOffset = 8;

    /// <summary>The offset of a table's length in its record.</summary>
    private const int RecordLength = 12;

    /// <summary>The tables, by tag.</summary>
    private readonly (uint Tag, int Offset, int Length)[] _tables;

    /// <summary>Initializes a new instance of the <see cref="SfntDirectory"/> class.</summary>
    /// <param name="tables">The tables.</param>
    private SfntDirectory((uint Tag, int Offset, int Length)[] tables) => _tables = tables;

    /// <summary>Gets the number of tables.</summary>
    internal int Count => _tables.Length;

    /// <summary>Gets the tables in directory order.</summary>
    internal ReadOnlySpan<(uint Tag, int Offset, int Length)> Tables => _tables;

    /// <summary>Reads a face's table directory.</summary>
    /// <param name="directory">The face's offset table and table records.</param>
    /// <param name="fileLength">The length of the file, so tables past its end are dropped.</param>
    /// <returns>The directory, or <see langword="null"/> when it is not a font.</returns>
    internal static SfntDirectory? Read(ReadOnlySpan<byte> directory, long fileLength)
    {
        var bytes = SfntHeaders.DirectoryBytes(directory);
        if (bytes == 0 || directory.Length < bytes)
        {
            return null;
        }

        var count = (bytes - HeaderBytes) / RecordBytes;
        var tables = new List<(uint Tag, int Offset, int Length)>(count);
        for (var i = 0; i < count; i++)
        {
            var record = directory.Slice(HeaderBytes + (i * RecordBytes), RecordBytes);
            var offset = BinaryPrimitives.ReadUInt32BigEndian(record[RecordOffset..]);
            var length = BinaryPrimitives.ReadUInt32BigEndian(record[RecordLength..]);
            if (offset + (long)length <= fileLength)
            {
                tables.Add((BinaryPrimitives.ReadUInt32BigEndian(record), (int)offset, (int)length));
            }
        }

        return new([.. tables]);
    }

    /// <summary>Finds a table.</summary>
    /// <param name="tag">The tag.</param>
    /// <param name="offset">The table's offset in the file.</param>
    /// <param name="length">The table's length.</param>
    /// <returns><see langword="true"/> when the face has the table.</returns>
    internal bool TryFind(uint tag, out int offset, out int length)
    {
        foreach (var table in _tables)
        {
            if (table.Tag != tag)
            {
                continue;
            }

            offset = table.Offset;
            length = table.Length;
            return true;
        }

        offset = 0;
        length = 0;
        return false;
    }

    /// <summary>Gets a table's bytes from the whole file.</summary>
    /// <param name="file">The file.</param>
    /// <param name="tag">The tag.</param>
    /// <returns>The table, or an empty span.</returns>
    internal ReadOnlySpan<byte> Table(ReadOnlySpan<byte> file, uint tag) =>
        TryFind(tag, out var offset, out var length) && offset + (long)length <= file.Length ? file.Slice(offset, length) : default;
}
