// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text;
using HyperPdf.Core;
using HyperPdf.Core.Text;
using HyperPdf.Core.Text.Fonts;

namespace HyperPdf.Engine;

/// <summary>
/// Chooses the font a text box is written in: the chosen installed family when it has
/// every character; else the closest built in family when that has every character; else the first installed font
/// that has them all; else whatever was found, showing missing characters as boxes.
/// </summary>
internal static class TextBoxFonts
{
    /// <summary>The largest font file tried as a fallback, so huge collections are not read just to check them.</summary>
    private const long MaxFileBytes = 64L * 1024 * 1024;

    /// <summary>The bits of a code point's block.</summary>
    private const int BlockShift = 7;

    /// <summary>The weight from which a face counts as bold.</summary>
    private const int BoldWeight = 600;

    /// <summary>The rank added for the wrong weight, which outweighs the wrong slant.</summary>
    private const int WeightMismatch = 2;

    /// <summary>Chooses the font to write text in.</summary>
    /// <param name="state">The viewer engine's reusable font state.</param>
    /// <param name="catalog">The installed fonts.</param>
    /// <param name="format">The format.</param>
    /// <param name="text">The text.</param>
    /// <returns>The font, or <see langword="null"/> when none can be used.</returns>
    internal static TextBoxFont? Resolve(TextBoxFontState state, FontCatalog catalog, TextFormat format, string text)
    {
        var match = StandardFontFamilies.IsStandard(format.FontFamily) ? null : catalog.Find(format.FontFamily, format.IsBold, format.IsItalic);
        var program = match is null ? null : state.Load(match.Face);
        if (program is not null && Covers(program, text))
        {
            var face = Required.Value(match);
            return Installed(state, program, face.SynthesizeBold, face.SynthesizeItalic);
        }

        var standard = ClosestStandard(state, catalog, format, match);
        if (StandardFontCoverage.CoversText(text))
        {
            return new(standard, null, standard, false, false);
        }

        if ((FindFallback(state, catalog, text, format) ?? FindBundled(state, text)) is { } fallback)
        {
            return fallback;
        }

        if (program is null)
        {
            return new(standard, null, standard, false, false);
        }

        var covering = Required.Value(match);
        return Installed(state, program, covering.SynthesizeBold, covering.SynthesizeItalic);
    }

    /// <summary>Determines whether a font has every character of some text, white space aside.</summary>
    /// <param name="program">The font.</param>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> when it has them all.</returns>
    internal static bool Covers(FontProgram program, string text)
    {
        foreach (var rune in text.EnumerateRunes())
        {
            if (!Rune.IsWhiteSpace(rune) && !Rune.IsControl(rune) && program.GlyphFor(rune.Value) == 0)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Orders the faces of a catalog for a style: those in the wanted weight and slant first, then the wanted weight, then the wanted slant.</summary>
    /// <param name="catalog">The installed fonts.</param>
    /// <param name="bold">Whether bold is wanted.</param>
    /// <param name="italic">Whether italic is wanted.</param>
    /// <returns>The faces in the order to try them.</returns>
    internal static FontFace[] Rank(FontCatalog catalog, bool bold, bool italic)
    {
        var faces = new FontFace[catalog.Faces.Length];
        var ranks = new int[faces.Length];
        for (var index = 0; index < faces.Length; index++)
        {
            faces[index] = catalog.Faces[index];
            ranks[index] = (faces[index].IsBold == bold ? 0 : WeightMismatch) + (faces[index].IsItalic == italic ? 0 : 1);
        }

        Array.Sort(ranks, faces);
        return faces;
    }

    /// <summary>Gets the built in font closest to a format's family, judged by the installed face when there is one.</summary>
    /// <param name="state">The viewer engine's reusable font state.</param>
    /// <param name="catalog">The installed fonts.</param>
    /// <param name="format">The format.</param>
    /// <param name="match">The installed face found, or <see langword="null"/>.</param>
    /// <returns>The built in font's shaper.</returns>
    private static StandardTextShaper ClosestStandard(TextBoxFontState state, FontCatalog catalog, TextFormat format, FontMatch? match)
    {
        var face = match?.Face ?? catalog.PreviewFace(format.FontFamily);
        var family = face is null ? StandardFontFamilies.Closest(format.FontFamily, false, false) : StandardFontFamilies.Closest(format.FontFamily, face.IsSerif, face.IsMonospace);
        return StandardTextShaper.For(state, family, format.IsBold, format.IsItalic);
    }

    /// <summary>Writes text in an installed font, embedded.</summary>
    /// <param name="state">The viewer engine's reusable font state.</param>
    /// <param name="program">The font.</param>
    /// <param name="bold">Whether bold is drawn in.</param>
    /// <param name="italic">Whether italic is drawn in.</param>
    /// <returns>The font to write with.</returns>
    private static TextBoxFont Installed(TextBoxFontState state, FontProgram program, bool bold, bool italic) =>
        new(state.Shapers.GetOrAdd(program, static font => new(font)), program, null, bold, italic);

    /// <summary>Finds an installed font with every character, remembering what was found for the text's script.</summary>
    /// <param name="state">The viewer engine's reusable font state.</param>
    /// <param name="catalog">The installed fonts.</param>
    /// <param name="text">The text.</param>
    /// <param name="format">The format, for the weight and slant wanted.</param>
    /// <returns>The font, or <see langword="null"/> when no installed font has every character.</returns>
    private static TextBoxFont? FindFallback(TextBoxFontState state, FontCatalog catalog, string text, TextFormat format)
    {
        var found = state.Found.GetValue(catalog, static _ => new());
        var key = new TextBoxFontState.FallbackKey(FirstUncommonBlock(text), format.IsBold, format.IsItalic);
        if (found.TryGetValue(key, out var cached) && FromFace(state, cached, text, format) is { } reused)
        {
            return reused;
        }

        if (Search(state, catalog, text, format) is not { } candidate)
        {
            return null;
        }

        var face = candidate.Face;
        var program = state.Remember(candidate);
        found[key] = face;
        return Installed(state, program, format.IsBold && face.Weight < BoldWeight, format.IsItalic && !face.IsItalic);
    }

    /// <summary>Finds a font that ships with the app for text no installed font has every character of.</summary>
    /// <param name="state">The engine's font state.</param>
    /// <param name="text">The text.</param>
    /// <returns>The font, or <see langword="null"/> when none has every character.</returns>
    private static TextBoxFont? FindBundled(TextBoxFontState state, string text) =>
        state.Scripts.OpenFor(text) is { } face && state.LoadBundled(face) is { } program ? Installed(state, program, false, false) : null;

    /// <summary>Uses an installed face when it covers all the requested text.</summary>
    /// <param name="state">The viewer engine's reusable font state.</param>
    /// <param name="face">The candidate face.</param>
    /// <param name="text">The text to show.</param>
    /// <param name="format">The requested style.</param>
    /// <returns>The font, or <see langword="null"/> when the face cannot show the text.</returns>
    private static TextBoxFont? FromFace(TextBoxFontState state, FontFace face, string text, TextFormat format) =>
        state.Load(face) is { } program && Covers(program, text)
            ? Installed(state, program, format.IsBold && face.Weight < BoldWeight, format.IsItalic && !face.IsItalic)
            : null;

    /// <summary>Gets the block of the first character outside Latin-1, which decides which fonts can show the text.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The block number.</returns>
    private static int FirstUncommonBlock(string text)
    {
        foreach (var rune in text.EnumerateRunes())
        {
            if (rune.Value > byte.MaxValue)
            {
                return rune.Value >> BlockShift;
            }
        }

        return 0;
    }

    /// <summary>Tries the installed faces, those in the wanted style first.</summary>
    /// <param name="state">The engine's retained font programs.</param>
    /// <param name="catalog">The installed fonts.</param>
    /// <param name="text">The text.</param>
    /// <param name="format">The format.</param>
    /// <returns>The first face with every character, or <see langword="null"/>.</returns>
    private static FontProgram? Search(TextBoxFontState state, FontCatalog catalog, string text, TextFormat format)
    {
        foreach (var face in state.RankedFaces(catalog, format.IsBold, format.IsItalic))
        {
            if (ReadCovering(state, face, text) is { } program)
            {
                return program;
            }
        }

        return null;
    }

    /// <summary>Reads a face, without retaining an unselected one, to see whether it has every character.</summary>
    /// <param name="state">The engine's retained font programs.</param>
    /// <param name="face">The face.</param>
    /// <param name="text">The text.</param>
    /// <returns>The program when it has them all, or null.</returns>
    private static FontProgram? ReadCovering(TextBoxFontState state, FontFace face, string text)
    {
        if (state.TryGetLoaded(face, out var loaded) && loaded is { } retained)
        {
            return Covers(retained, text) ? retained : null;
        }

        if (state.KnownToLack(face, text))
        {
            return null;
        }

        try
        {
            var file = new FileInfo(face.Path);
            if (!file.Exists || file.Length > MaxFileBytes)
            {
                state.NoteUnreadable(face);
                return null;
            }

            var program = FontProgram.FromBytes(face, File.ReadAllBytes(face.Path));
            return program is not null && CoversOrNote(state, program, text) ? program : null;
        }
        catch (IOException)
        {
            state.NoteUnreadable(face);
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            state.NoteUnreadable(face);
            return null;
        }
    }

    /// <summary>Checks that a font has every character of some text, remembering the first it lacks.</summary>
    /// <param name="state">The engine's retained font programs.</param>
    /// <param name="program">The font.</param>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> when it has them all.</returns>
    private static bool CoversOrNote(TextBoxFontState state, FontProgram program, string text)
    {
        var missing = FirstMissing(program, text);
        if (missing >= 0)
        {
            state.NoteLacks(program.Face, missing);
        }

        return missing < 0;
    }

    /// <summary>Finds the first character of some text that a font has no glyph for, white space aside.</summary>
    /// <param name="program">The font.</param>
    /// <param name="text">The text.</param>
    /// <returns>The code point, or -1 when the font has them all.</returns>
    private static int FirstMissing(FontProgram program, string text)
    {
        foreach (var rune in text.EnumerateRunes())
        {
            if (!Rune.IsWhiteSpace(rune) && !Rune.IsControl(rune) && program.GlyphFor(rune.Value) == 0)
            {
                return rune.Value;
            }
        }

        return -1;
    }
}
