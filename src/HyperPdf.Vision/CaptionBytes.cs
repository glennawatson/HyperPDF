// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Vision;

/// <summary>Maps the characters of the captioning vocabulary to bytes.</summary>
internal static class CaptionBytes
{
    /// <summary>The count of byte values.</summary>
    private const int ByteValues = 256;

    /// <summary>The first printable character the bytes map to themselves.</summary>
    private const int FirstPrintable = '!';

    /// <summary>The last printable ASCII character.</summary>
    private const int LastPrintable = '~';

    /// <summary>The first printable character of the Latin-1 range that maps to itself.</summary>
    private const int FirstLatin = 0xA1;

    /// <summary>The last of the first Latin-1 run that maps to itself.</summary>
    private const int LastLatinRunOne = 0xAC;

    /// <summary>The first of the second Latin-1 run that maps to itself.</summary>
    private const int FirstLatinRunTwo = 0xAE;

    /// <summary>Builds the map from a token character to the byte it stands for.</summary>
    /// <returns>The map.</returns>
    internal static Dictionary<char, byte> BuildByteMap()
    {
        var map = new Dictionary<char, byte>(ByteValues);
        var extra = 0;
        for (var value = 0; value < ByteValues; value++)
        {
            var identity = value is >= FirstPrintable and <= LastPrintable or >= FirstLatin and <= LastLatinRunOne or >= FirstLatinRunTwo and <= byte.MaxValue;
            map[(char)(identity ? value : ByteValues + extra)] = (byte)value;
            extra += identity ? 0 : 1;
        }

        return map;
    }
}
