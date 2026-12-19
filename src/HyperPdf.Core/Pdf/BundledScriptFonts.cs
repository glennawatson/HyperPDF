// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Text;

namespace HyperPdf.Engine;

/// <summary>
/// Holds the Noto Sans fonts that ship inside the app for scripts that many machines have no font for, such as Khmer or
/// Myanmar. They are the last choice: an installed font is used first, and these draw the characters only when none has
/// them. Each font is read from the assembly and opened once, when the first character of its script needs it. One instance
/// serves one owner; it is safe to use from many threads.
/// </summary>
[DebuggerDisplay("BundledScriptFonts: {_opened.Length} scripts")]
public sealed class BundledScriptFonts
{
    /// <summary>The opened fonts by script; a slot stays empty until its script is first needed.</summary>
    private readonly ScreenFontFace?[] _opened = new ScreenFontFace?[ScriptFontCoverage.Count];

    /// <summary>Which scripts were tried, so a font that cannot be read is not read again.</summary>
    private readonly bool[] _tried = new bool[ScriptFontCoverage.Count];

    /// <summary>Guards opening a font.</summary>
    private readonly Lock _gate = new();

    /// <summary>Opens the bundled font for a character.</summary>
    /// <param name="codePoint">The character.</param>
    /// <returns>The font, or <see langword="null"/> when no bundled font has the character.</returns>
    public ScreenFontFace? Open(int codePoint)
    {
        var index = ScriptFontCoverage.IndexOf(codePoint);
        if (index < 0)
        {
            return null;
        }

        var face = Volatile.Read(ref _opened[index]) ?? Read(index);
        return face is not null && face.Program.GetGlyphByUnicode(codePoint) > 0 ? face : null;
    }

    /// <summary>Opens the bundled font that has every character of some text, if there is one.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The font for the script of the text's first character that has a bundled font, or <see langword="null"/> when none has all of it.</returns>
    public ScreenFontFace? OpenFor(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        ScreenFontFace? face = null;
        foreach (var rune in text.EnumerateRunes())
        {
            if (rune.Value <= byte.MaxValue || face is not null)
            {
                continue;
            }

            face = Open(rune.Value);
        }

        return face is not null && ScriptFontCoverage.Covers(face, text) ? face : null;
    }

    /// <summary>Opens the font of a range once, and keeps it.</summary>
    /// <param name="index">The range.</param>
    /// <returns>The font, or <see langword="null"/> when it cannot be read.</returns>
    private ScreenFontFace? Read(int index)
    {
        lock (_gate)
        {
            if (_opened[index] is { } known || _tried[index])
            {
                return _opened[index];
            }

            _tried[index] = true;
            var face = ScriptFontCoverage.Unpack(ScriptFontCoverage.FamilyOf(index)) is { } file ? ScreenFontFace.Open(file, 0) : null;
            Volatile.Write(ref _opened[index], face);
            return face;
        }
    }
}
