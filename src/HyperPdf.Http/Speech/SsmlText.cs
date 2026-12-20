// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Text;

namespace HyperPdf.Http.Speech;

/// <summary>Writes text into speech markup safely.</summary>
internal static class SsmlText
{
    /// <summary>The characters XML text and attribute values escape.</summary>
    private static readonly SearchValues<char> XmlSpecials = SearchValues.Create("<>&\"'");

    /// <summary>Appends fixed UTF-8 bytes.</summary>
    /// <param name="buffer">The buffer.</param>
    /// <param name="length">The bytes written so far; moved on.</param>
    /// <param name="bytes">The bytes.</param>
    internal static void Literal(byte[] buffer, ref int length, ReadOnlySpan<byte> bytes)
    {
        bytes.CopyTo(buffer.AsSpan(length));
        length += bytes.Length;
    }

    /// <summary>Appends text as UTF-8 with the five XML special characters escaped.</summary>
    /// <param name="buffer">The buffer.</param>
    /// <param name="length">The bytes written so far; moved on.</param>
    /// <param name="text">The text.</param>
    internal static void Escaped(byte[] buffer, ref int length, ReadOnlySpan<char> text)
    {
        while (!text.IsEmpty)
        {
            var special = text.IndexOfAny(XmlSpecials);
            if (special < 0)
            {
                length += Encoding.UTF8.GetBytes(text, buffer.AsSpan(length));
                return;
            }

            length += Encoding.UTF8.GetBytes(text[..special], buffer.AsSpan(length));
            Literal(buffer, ref length, Replacement(text[special]));
            text = text[(special + 1)..];
        }
    }

    /// <summary>Gets the XML entity for an escaped character.</summary>
    /// <param name="special">The character.</param>
    /// <returns>The entity as UTF-8.</returns>
    private static ReadOnlySpan<byte> Replacement(char special) => special switch
    {
        '<' => "&lt;"u8,
        '>' => "&gt;"u8,
        '&' => "&amp;"u8,
        '"' => "&quot;"u8,
        _ => "&apos;"u8,
    };
}
