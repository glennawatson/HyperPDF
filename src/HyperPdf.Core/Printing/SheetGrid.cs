// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Geometry;

namespace HyperPdf.Core.Printing;

/// <summary>Arranges several pages on one sheet, the way print dialogs do.</summary>
public static class SheetGrid
{
    /// <summary>A4 width in points.</summary>
    private const float A4Width = 595.28F;

    /// <summary>A4 height in points.</summary>
    private const float A4Height = 841.89F;

    /// <summary>Letter width in points.</summary>
    private const float LetterWidth = 612F;

    /// <summary>Letter height in points.</summary>
    private const float LetterHeight = 792F;

    /// <summary>A3 height in points; its width is the A4 height.</summary>
    private const float A3Height = 1190.55F;

    /// <summary>A5 width in points; its height is the A4 width.</summary>
    private const float A5Width = 419.53F;

    /// <summary>Legal height in points; its width is the Letter width.</summary>
    private const float LegalHeight = 1008F;

    /// <summary>Tabloid height in points; its width is the Letter height.</summary>
    private const float TabloidHeight = 1224F;

    /// <summary>Two pages side by side.</summary>
    private const int Two = 2;

    /// <summary>A two by two grid.</summary>
    private const int Four = 4;

    /// <summary>A three by two grid.</summary>
    private const int Six = 6;

    /// <summary>A three by three grid.</summary>
    private const int Nine = 9;

    /// <summary>A four by four grid.</summary>
    private const int Sixteen = 16;

    /// <summary>Three columns or rows.</summary>
    private const int Three = 3;

    /// <summary>Gets the choices offered for pages per sheet.</summary>
    public static int[] Choices { get; } = [1, Two, Four, Six, Nine, Sixteen];

    /// <summary>Gets the grid for a number of pages per sheet; two and six pages turn the sheet sideways.</summary>
    /// <param name="pagesPerSheet">The pages per sheet.</param>
    /// <returns>The grid.</returns>
    public static SheetGridShape GetGrid(int pagesPerSheet) => pagesPerSheet switch
    {
        Two => new(Two, 1, true),
        Four => new(Two, Two, false),
        Six => new(Three, Two, true),
        Nine => new(Three, Three, false),
        Sixteen => new(Four, Four, false),
        _ => new(1, 1, false),
    };

    /// <summary>Gets a sheet's size in points, sideways when the grid asks for it.</summary>
    /// <param name="paper">The paper.</param>
    /// <param name="landscape">Whether the sheet is sideways.</param>
    /// <returns>The size.</returns>
    public static PageSize GetSheetSize(PaperSize paper, bool landscape)
    {
        var size = paper switch
        {
            PaperSize.Letter => new PageSize(LetterWidth, LetterHeight),
            PaperSize.A3 => new(A4Height, A3Height),
            PaperSize.A5 => new(A5Width, A4Width),
            PaperSize.Legal => new(LetterWidth, LegalHeight),
            PaperSize.Tabloid => new(LetterHeight, TabloidHeight),
            _ => new(A4Width, A4Height),
        };
        return landscape ? new(size.Height, size.Width) : size;
    }
}
