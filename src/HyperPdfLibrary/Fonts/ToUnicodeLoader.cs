// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdfLibrary.Fonts.CMaps;
using HyperPdfLibrary.Objects;

namespace HyperPdfLibrary.Fonts;

/// <summary>Reads a font's /ToUnicode stream; a name such as /Identity-H is ignored because /ToUnicode must be a stream (ISO 32000-2, 9.10.3).</summary>
internal static class ToUnicodeLoader
{
    /// <summary>Parses /ToUnicode.</summary>
    /// <param name="font">The font dictionary.</param>
    /// <param name="cancellationToken">Cancels this operation.</param>
    /// <returns>The map, or <see langword="null"/> when the font has none or it is damaged.</returns>
    internal static ToUnicodeMap? Load(PdfDictionary font, CancellationToken cancellationToken = default)
    {
        if (font.GetStream(KnownName.ToUnicode) is not { } stream)
        {
            return null;
        }

        try
        {
            var map = ToUnicodeMap.Parse(stream.DecodeToArray(cancellationToken));
            return map.Count > 0 ? map : null;
        }
        catch (Exception ex) when (FontLoadErrors.IsDamagedData(ex))
        {
            return null;
        }
    }
}
