// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Ocr.Lstm;

/// <summary>Reads the characters a recognition model names.</summary>
internal static class CharacterNames
{
    /// <summary>The name the character set file gives the space.</summary>
    private const string SpaceName = "NULL";

    /// <summary>Gets the character a line of the file describes.</summary>
    /// <param name="line">The line.</param>
    /// <returns>The character's text.</returns>
    internal static string NameOf(ReadOnlySpan<char> line)
    {
        var end = line.IndexOfAny(' ', '\t');
        var name = end < 0 ? line : line[..end];
        return name.SequenceEqual(SpaceName) ? " " : name.ToString();
    }
}
