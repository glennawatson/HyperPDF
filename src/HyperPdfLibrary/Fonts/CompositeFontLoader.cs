// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdfLibrary.Fonts.CMaps;
using HyperPdfLibrary.Fonts.Data;
using HyperPdfLibrary.Fonts.Programs;
using HyperPdfLibrary.Objects;

namespace HyperPdfLibrary.Fonts;

/// <summary>Loads /Type0 fonts and their single descendant CIDFont (ISO 32000-2, 9.7).</summary>
internal static class CompositeFontLoader
{
    /// <summary>The default /DW.</summary>
    private const float DefaultWidth = 1000;

    /// <summary>The default vertical origin y of /DW2.</summary>
    private const float DefaultOriginY = 880;

    /// <summary>The default vertical advance of /DW2.</summary>
    private const float DefaultVerticalAdvance = -1000;

    /// <summary>The glyph space units per text space unit.</summary>
    private const float GlyphUnits = 1000;

    /// <summary>Loads a composite font.</summary>
    /// <param name="font">The /Type0 font dictionary.</param>
    /// <param name="cancellationToken">Cancels this operation.</param>
    /// <returns>The font, or <see langword="null"/> when it has no single descendant or no /Encoding, both of which Table 121 requires.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static PdfCompositeFont? Load(PdfDictionary font, CancellationToken cancellationToken = default) =>
        Load(font, PdfFontResources.For(font), cancellationToken);

    /// <summary>Loads a composite font with resources selected by the caller.</summary>
    /// <param name="font">The /Type0 font dictionary.</param>
    /// <param name="resources">The selected resources.</param>
    /// <param name="cancellationToken">Cancels this operation.</param>
    /// <returns>The font, or <see langword="null"/> when it lacks a descendant or encoding.</returns>
    internal static PdfCompositeFont? Load(PdfDictionary font, PdfFontResources resources, CancellationToken cancellationToken)
    {
        if (font.GetArray(KnownName.DescendantFonts) is not { Count: 1 } descendants || descendants.GetDictionary(0) is not { } cidFont)
        {
            return null;
        }

        if (ReadCMap(resources, font, cancellationToken) is not { } cmap)
        {
            return null;
        }

        var descriptor = FontDescriptor.Read(cidFont.GetDictionary(KnownName.FontDescriptor));
        var program = EmbeddedFontLoader.Load(descriptor, cancellationToken);
        var toUnicode = ToUnicodeLoader.Load(font, cancellationToken);
        var baseFont = PdfNames.BaseFontOf(cidFont);
        var collection = ReadCollection(cmap, cidFont);
        GlyphSource source;
        if (program is not null)
        {
            source = new ProgramGlyphSource(program);
        }
        else
        {
            var matcher = SystemFontMatcher.For(font, resources);
            source = matcher.Match(new(baseFont, StandardFont.None, descriptor.Flags, descriptor.Weight, collection));
        }

        var route = program is null ? CidGlyphRoute.Identity : ChooseRoute(cidFont, program, cancellationToken);
        var metrics = new FontMetrics(
            (descriptor.Ascent != 0 ? descriptor.Ascent : source.Ascent) / GlyphUnits,
            (descriptor.Descent != 0 ? descriptor.Descent : source.Descent) / GlyphUnits,
            FontStyle.IsBold(descriptor.Flags, descriptor.Weight, baseFont),
            false);
        var data = new CompositeFontData(
            cmap,
            source,
            route,
            CidMetricsTable.ReadWidths(cidFont.GetArray(KnownName.W)),
            cidFont.Get(KnownName.DW).IsNumber ? cidFont.GetSingle(KnownName.DW) : DefaultWidth,
            cmap.IsVertical ? CidMetricsTable.ReadVertical(cidFont.GetArray(KnownName.W2)) : CidMetricsTable.Empty,
            ReadVerticalDefault(cidFont.GetArray(KnownName.DW2)),
            toUnicode,
            CidToUnicodeTable.Get(resources, collection),
            metrics);
        return new(font, data, resources);
    }

    /// <summary>Reads /Encoding: a predefined CMap name or an embedded CMap stream.</summary>
    /// <param name="resources">The selected font resources.</param>
    /// <param name="font">The font dictionary.</param>
    /// <param name="cancellationToken">Cancels this operation.</param>
    /// <returns>The CMap, or <see langword="null"/> when /Encoding is missing or damaged.</returns>
    private static CompositeCMap? ReadCMap(PdfFontResources resources, PdfDictionary font, CancellationToken cancellationToken)
    {
        var encoding = font.Get(KnownName.Encoding);
        if (encoding.TryGetName(out var name))
        {
            return PredefinedCMaps.Get(resources, PdfNames.Spell(font, name));
        }

        if (encoding.AsStream() is not { } stream)
        {
            return null;
        }

        try
        {
            // An embedded CMap does not say what its codes mean, so they have no text without /ToUnicode.
            var map = CMap.ParseWithResources(stream.DecodeToArray(cancellationToken), resources);
            return new(map, CidCoding.Unknown, CjkScript.None);
        }
        catch (Exception ex) when (FontLoadErrors.IsDamagedData(ex))
        {
            return null;
        }
    }

    /// <summary>Chooses how CIDs become glyph ids in an embedded program.</summary>
    /// <param name="cidFont">The descendant font.</param>
    /// <param name="program">The program.</param>
    /// <param name="cancellationToken">Cancels this operation.</param>
    /// <returns>The route.</returns>
    private static CidGlyphRoute ChooseRoute(PdfDictionary cidFont, FontProgram program, CancellationToken cancellationToken)
    {
        if (cidFont.GetStream(KnownName.CIDToGIDMap) is { } table)
        {
            try
            {
                return new(table.DecodeToArray(cancellationToken), null);
            }
            catch (Exception ex) when (FontLoadErrors.IsDamagedData(ex))
            {
                return CidGlyphRoute.Identity;
            }
        }

        // Without /CIDToGIDMap the CID is the glyph id of a TrueType program (ISO 32000-2, 9.7.4.2, Identity default).
        return program is CffProgram { IsCidKeyed: true } cff ? new(null, cff) : CidGlyphRoute.Identity;
    }

    /// <summary>Finds the font's character collection (ISO 32000-2, 9.7.3): the predefined CMap's, else /CIDSystemInfo /Ordering.</summary>
    /// <param name="cmap">The CMap.</param>
    /// <param name="cidFont">The descendant font.</param>
    /// <returns>The collection.</returns>
    private static CjkScript ReadCollection(CompositeCMap cmap, PdfDictionary cidFont) =>
        cmap.Collection != CjkScript.None ? cmap.Collection : ReadScript(cidFont);

    /// <summary>Reads the CJK script from /CIDSystemInfo /Ordering.</summary>
    /// <param name="cidFont">The descendant font.</param>
    /// <returns>The script.</returns>
    private static CjkScript ReadScript(PdfDictionary cidFont)
    {
        if (cidFont.GetDictionary(KnownName.CIDSystemInfo) is not { } info)
        {
            return CjkScript.None;
        }

        var ordering = info.GetStringBytes(KnownName.Ordering);
        if (ordering.SequenceEqual("Japan1"u8))
        {
            return CjkScript.Japanese;
        }

        if (ordering.SequenceEqual("GB1"u8))
        {
            return CjkScript.SimplifiedChinese;
        }

        if (ordering.SequenceEqual("CNS1"u8))
        {
            return CjkScript.TraditionalChinese;
        }

        return ordering.SequenceEqual("Korea1"u8) ? CjkScript.Korean : CjkScript.None;
    }

    /// <summary>Reads /DW2.</summary>
    /// <param name="array">The array, or <see langword="null"/>.</param>
    /// <returns>The vertical defaults.</returns>
    private static VerticalDefault ReadVerticalDefault(PdfArray? array) =>
        array is { Count: >= 1 + 1 } ? new(array.GetSingle(0), array.GetSingle(1)) : new(DefaultOriginY, DefaultVerticalAdvance);
}
