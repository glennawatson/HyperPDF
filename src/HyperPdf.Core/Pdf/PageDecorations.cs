// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using HyperPdf.Core;
using HyperPdf.Core.Documents;
using HyperPdfLibrary.Annotations;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.PageObjects;

namespace HyperPdf.Engine;

/// <summary>Turns the app's choices for headers, footers and watermarks into the library's.</summary>
internal static class PageDecorations
{
    /// <summary>The number of fonts of one family: regular, bold, slanted and both.</summary>
    private const int LooksPerFamily = 4;

    /// <summary>Added to the font number of a family for bold.</summary>
    private const int BoldStep = 1;

    /// <summary>Added to the font number of a family for slanted letters.</summary>
    private const int ItalicStep = 2;

    /// <summary>The largest value of a colour channel, which an 8 bit channel is divided by.</summary>
    private const float ChannelMaximum = 255F;

    /// <summary>The bits a channel is shifted by to reach the red, green and blue of a colour.</summary>
    private const int RedShift = 16;

    /// <summary>The bits a channel is shifted by to reach the green of a colour.</summary>
    private const int GreenShift = 8;

    /// <summary>The mask of one 8 bit channel.</summary>
    private const uint ChannelMask = 0xFF;

    /// <summary>Makes the library's text style from a stamp.</summary>
    /// <param name="stamp">The stamp.</param>
    /// <returns>The style.</returns>
    internal static PdfTextWatermarkStyle StyleOf(PageTextStamp stamp) => new()
    {
        Font = FontFor(stamp),
        FontSize = stamp.FontSize,
        Red = Channel(stamp.Color, RedShift),
        Green = Channel(stamp.Color, GreenShift),
        Blue = Channel(stamp.Color, 0),
    };

    /// <summary>Makes the library's placement options from a stamp.</summary>
    /// <param name="stamp">The stamp.</param>
    /// <returns>The options.</returns>
    internal static PdfWatermarkOptions OptionsOf(PageTextStamp stamp) => new()
    {
        Anchor = AnchorFor(stamp.Anchor),
        Margin = stamp.Margin,
        RotationDegrees = stamp.RotationDegrees,
        Opacity = stamp.Opacity,
        Behind = stamp.Behind,
    };

    /// <summary>Writes the content that fills a page's crop box with a colour.</summary>
    /// <param name="content">The page.</param>
    /// <param name="argb">The colour.</param>
    /// <returns>The content stream text, which saves the state, fills the box and restores the state.</returns>
    internal static byte[] Fill(PdfPageContent content, uint argb)
    {
        var box = Required.Value(content.Page).CropBox;
        var red = Channel(argb, RedShift);
        var green = Channel(argb, GreenShift);
        var blue = Channel(argb, 0);
        return System.Text.Encoding.ASCII.GetBytes(string.Create(
            CultureInfo.InvariantCulture,
            $"q\n{red:0.###} {green:0.###} {blue:0.###} rg\n{box.Left:0.###} {box.Bottom:0.###} {box.Right - box.Left:0.###} {box.Top - box.Bottom:0.###} re\nf\nQ\n"));
    }

    /// <summary>Gets the font of a stamp.</summary>
    /// <param name="stamp">The stamp.</param>
    /// <returns>The standard font of the stamp's look.</returns>
    private static AppearanceFont FontFor(PageTextStamp stamp) =>
        (AppearanceFont)(((int)stamp.Family * LooksPerFamily) + (stamp.Bold ? BoldStep : 0) + (stamp.Italic ? ItalicStep : 0));

    /// <summary>Gets one channel of an opaque ARGB colour as a share of full strength.</summary>
    /// <param name="argb">The colour.</param>
    /// <param name="shift">How far the channel is shifted from the low end.</param>
    /// <returns>The channel from 0 to 1.</returns>
    private static float Channel(uint argb, int shift) => ((argb >> shift) & ChannelMask) / ChannelMaximum;

    /// <summary>Gets the library's anchor for a stamp's anchor.</summary>
    /// <param name="anchor">The stamp's anchor.</param>
    /// <returns>The library's anchor.</returns>
    private static PdfWatermarkAnchor AnchorFor(PageStampAnchor anchor) => anchor switch
    {
        PageStampAnchor.TopLeft => PdfWatermarkAnchor.TopLeft,
        PageStampAnchor.TopCenter => PdfWatermarkAnchor.TopCenter,
        PageStampAnchor.TopRight => PdfWatermarkAnchor.TopRight,
        PageStampAnchor.BottomLeft => PdfWatermarkAnchor.BottomLeft,
        PageStampAnchor.BottomCenter => PdfWatermarkAnchor.BottomCenter,
        PageStampAnchor.BottomRight => PdfWatermarkAnchor.BottomRight,
        PageStampAnchor.MiddleLeft => PdfWatermarkAnchor.MiddleLeft,
        PageStampAnchor.MiddleRight => PdfWatermarkAnchor.MiddleRight,
        _ => PdfWatermarkAnchor.Center,
    };
}
