// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Annotations;
using HyperPdf.ViewModels.Markup;
using HyperPdf.Viewer.Icons;

namespace HyperPdf.Viewer.Chrome;

/// <summary>Lays out the bar of marking tools, shown under the toolbar while the user is annotating.</summary>
internal static class ChromeMarkBar
{
    /// <summary>The colours a new mark can have, in the order the colour button steps through them.</summary>
    private static readonly uint[] MarkColors =
    [
        AnnotationColors.Sand, AnnotationColors.Sage, AnnotationColors.Slate, AnnotationColors.Clay, AnnotationColors.Heather, AnnotationColors.Peach,
        AnnotationColors.Stone, AnnotationColors.Ink,
    ];

    /// <summary>Picks the colour after the one in use, by its name, which also recolours the mark that is picked.</summary>
    /// <param name="marks">The marking tools.</param>
    /// <returns>The name of the next colour.</returns>
    internal static string NextColor(AnnotationsViewModel marks)
    {
        var colors = MarkColors.AsSpan();
        return AnnotationNames.GetColor(colors[(colors.IndexOf(marks.Color) + 1) % colors.Length]);
    }

    /// <summary>Picks the line width after the one in use, by its name.</summary>
    /// <param name="marks">The marking tools.</param>
    /// <returns>The name of the next line width.</returns>
    internal static string NextWidth(AnnotationsViewModel marks)
    {
        var widths = AnnotationsViewModel.LineWidths;
        var at = 0;
        while (at < widths.Length && widths[at].Value < marks.LineWidth)
        {
            at++;
        }

        return widths[(at + 1) % widths.Length].NameKey;
    }

    /// <summary>Gets the icon of a tool.</summary>
    /// <param name="tool">The tool.</param>
    /// <returns>The icon.</returns>
    internal static ChromeIcon IconOf(AnnotationTool tool) => tool switch
    {
        AnnotationTool.Select => ChromeIcon.Cursor,
        AnnotationTool.Highlight => ChromeIcon.Highlight,
        AnnotationTool.Underline => ChromeIcon.Underline,
        AnnotationTool.StrikeOut => ChromeIcon.Strike,
        AnnotationTool.Draw => ChromeIcon.Draw,
        AnnotationTool.Note => ChromeIcon.Note,
        AnnotationTool.Text => ChromeIcon.Text,
        AnnotationTool.Rectangle => ChromeIcon.Box,
        AnnotationTool.Ellipse => ChromeIcon.Oval,
        AnnotationTool.Arrow => ChromeIcon.Arrow,
        _ => ChromeIcon.Line,
    };

    /// <summary>Gets the name of a tool as its button shows it.</summary>
    /// <param name="tool">The tool.</param>
    /// <returns>The name.</returns>
    internal static string NameOf(AnnotationTool tool) => tool switch
    {
        AnnotationTool.Select => UiText.Get("Select"),
        AnnotationTool.Highlight => UiText.Get("Highlight"),
        AnnotationTool.Underline => UiText.Get("Underline"),
        AnnotationTool.StrikeOut => UiText.Get("Strike out"),
        AnnotationTool.Draw => UiText.Get("Draw"),
        AnnotationTool.Note => UiText.Get("Note"),
        AnnotationTool.Text => UiText.Get("Text"),
        AnnotationTool.Rectangle => UiText.Get("Box"),
        AnnotationTool.Ellipse => UiText.Get("Oval"),
        AnnotationTool.Arrow => UiText.Get("Arrow"),
        _ => UiText.Get("Line"),
    };
}
