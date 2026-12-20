// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPdf.Core;
using HyperPdf.Core.Text.Layout;
using HyperPdfLibrary.Annotations;

namespace HyperPdf.Engine;

/// <summary>
/// Lays text out in one of the built in fonts from their standard metrics. Each glyph is the character's WinAnsi code,
/// which is also the byte written; characters the fonts lack get code 0 and no width. The vertical metrics
/// follow the fonts' standard ascent and descent.
/// </summary>
[DebuggerDisplay("StandardTextShaper: {Font}")]
internal sealed class StandardTextShaper : ITextShaper
{
    /// <summary>The number of built in fonts.</summary>
    internal const int FontCount = 12;

    /// <summary>Where the underline sits in all three families, a tenth of an em below the baseline.</summary>
    private const float Underline = -0.1F;

    /// <summary>The underline thickness in all three families.</summary>
    private const float UnderlineWidth = 0.05F;

    /// <summary>Initializes a new instance of the <see cref="StandardTextShaper"/> class.</summary>
    /// <param name="font">The font.</param>
    private StandardTextShaper(AppearanceFont font) => Font = font;

    /// <inheritdoc/>
    public float Ascent => AppearanceFontMetrics.GetAscent(Font);

    /// <inheritdoc/>
    public float Descent => AppearanceFontMetrics.GetDescent(Font);

    /// <inheritdoc/>
    public float UnderlinePosition => Underline;

    /// <inheritdoc/>
    public float UnderlineThickness => UnderlineWidth;

    /// <summary>Gets the font.</summary>
    internal AppearanceFont Font { get; }

    /// <inheritdoc/>
    public bool Shape(ReadOnlySpan<char> text, List<ShapedGlyph> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        for (var i = 0; i < text.Length; i++)
        {
            var code = AppearanceFontMetrics.TryEncode(text[i], out var encoded) ? encoded : (byte)0;
            output.Add(new(code, i, AppearanceFontMetrics.GetAdvance(Font, code), 0, 0));
        }

        return false;
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Covers(int codePoint) => AppearanceFontMetrics.TryEncode(codePoint, out _);

    /// <summary>Gets the shaper of a built in family in a style.</summary>
    /// <param name="state">The engine's reusable font state.</param>
    /// <param name="family">The standard family; anything else is treated as Helvetica.</param>
    /// <param name="bold">Whether bold.</param>
    /// <param name="italic">Whether italic.</param>
    /// <returns>The shaper.</returns>
    internal static StandardTextShaper For(TextBoxFontState state, string family, bool bold, bool italic)
    {
        var font = AppearanceFontMetrics.FromStyle(StandardFontCoverage.FamilyIndex(family), bold, italic);
        ref var slot = ref state.StandardShapers[(int)font];
        return Volatile.Read(ref slot) ?? Interlocked.CompareExchange(ref slot, new(font), null) ?? Required.Value(Volatile.Read(ref slot));
    }
}
