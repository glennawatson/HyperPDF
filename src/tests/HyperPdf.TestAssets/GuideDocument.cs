// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text;

namespace HyperPdf.TestAssets;

/// <summary>Builds the garden plan that the pictures in the user guide show: three full pages with bookmarks, review comments, a chart, a map and a form.</summary>
public static class GuideDocument
{
    /// <summary>The first page: what the plan is, and a chart.</summary>
    private const string PlanPage = """
        0.16 0.36 0.24 rg 0 752 612 40 re f
        1 g BT /F2 12 Tf 54 767 Td (Riverside Community Garden) Tj ET
        0.16 0.36 0.24 rg BT /F2 28 Tf 54 696 Td (Garden Plan for Spring) Tj ET
        0.1 g
        BT /F1 13 Tf 54 664 Td 18 TL
        (The garden opens on the first Saturday of spring. This plan says what we will) Tj T*
        (grow, who looks after each bed, and how to ask for a plot of your own.) Tj T*
        T* (Everyone is welcome. You do not need to have grown anything before, and tools) Tj T*
        (are kept in the shed beside the gate.) Tj ET
        0.16 0.36 0.24 rg BT /F2 18 Tf 54 552 Td (What we will grow) Tj ET
        0.1 g
        BT /F1 13 Tf 54 526 Td 18 TL
        (Beds are shared by season. The chart shows how many of the forty beds go to) Tj T*
        (each crop. Herbs sit nearest the path so that anyone can pick them.) Tj ET
        0.82 G 0.5 w 150 300 m 540 300 l S 150 350 m 540 350 l S 150 400 m 540 400 l S 150 450 m 540 450 l S
        0.30 0.56 0.36 rg 170 300 60 150 re f
        0.85 0.55 0.22 rg 265 300 60 110 re f
        0.45 0.40 0.68 rg 360 300 60 70 re f
        0.24 0.54 0.66 rg 455 300 60 50 re f
        0.1 g
        BT /F1 12 Tf 174 282 Td (Greens) Tj 92 0 Td (Squash) Tj 100 0 Td (Herbs) Tj 92 0 Td (Flowers) Tj ET
        BT /F2 12 Tf 192 456 Td (15) Tj 95 -40 Td (11) Tj 99 -40 Td (7) Tj 95 -20 Td (5) Tj ET
        BT /F1 11 Tf 54 372 Td (Number) Tj 0 -14 Td (of beds) Tj ET
        0.16 0.36 0.24 rg BT /F2 18 Tf 54 236 Td (Working days) Tj ET
        0.1 g
        BT /F1 13 Tf 54 210 Td 20 TL
        (Saturday mornings   9:00 to 12:00   Planting and weeding) Tj T*
        (Wednesday evenings   17:30 to 19:00   Watering) Tj T*
        (First Sunday of the month   10:00 to 14:00   Shared lunch) Tj ET
        0.45 g BT /F1 10 Tf 54 40 Td (Page 1 of 3) Tj ET
        """;

    /// <summary>The second page: a map of the beds.</summary>
    private const string MapPage = """
        0.16 0.36 0.24 rg 0 752 612 40 re f
        1 g BT /F2 12 Tf 54 767 Td (Riverside Community Garden) Tj ET
        0.16 0.36 0.24 rg BT /F2 28 Tf 54 696 Td (Map of the Beds) Tj ET
        0.1 g BT /F1 13 Tf 54 664 Td (The map is drawn to scale. One centimetre on the page is one metre outside.) Tj ET
        0.93 0.95 0.90 rg 54 200 504 430 re f
        0.80 0.74 0.62 rg 286 200 40 430 re f 54 395 504 40 re f
        0.30 0.56 0.36 rg 78 460 180 60 re f 78 545 180 60 re f
        0.85 0.55 0.22 rg 354 460 180 60 re f 354 545 180 60 re f
        0.45 0.40 0.68 rg 78 310 180 60 re f
        0.24 0.54 0.66 rg 354 310 180 60 re f
        0.55 g 354 225 80 60 re f
        1 g
        BT /F2 14 Tf 130 570 Td (Greens A) Tj 0 -85 Td (Greens B) Tj 4 -150 Td (Herbs) Tj ET
        BT /F2 14 Tf 408 570 Td (Squash A) Tj 0 -85 Td (Squash B) Tj 6 -150 Td (Flowers) Tj ET
        BT /F2 14 Tf 376 250 Td (Shed) Tj ET
        0.1 g BT /F1 12 Tf 64 410 Td (Main path, 1.2 metres wide) Tj ET
        0.1 G 1 w 78 170 m 258 170 l S 78 164 m 78 176 l S 258 164 m 258 176 l S
        BT /F1 11 Tf 150 154 Td (6 metres) Tj ET
        0.45 g BT /F1 10 Tf 54 40 Td (Page 2 of 3) Tj ET
        """;

    /// <summary>The third page: a form that asks for a plot.</summary>
    private const string FormPage = """
        0.16 0.36 0.24 rg 0 752 612 40 re f
        1 g BT /F2 12 Tf 54 767 Td (Riverside Community Garden) Tj ET
        0.16 0.36 0.24 rg BT /F2 28 Tf 54 696 Td (Ask for a Plot) Tj ET
        0.1 g
        BT /F1 13 Tf 54 664 Td 18 TL
        (Fill in this page and leave it in the box by the gate, or send it to us.) Tj ET
        BT /F1 13 Tf 54 612 Td (Your name) Tj 0 -50 Td (Telephone) Tj 0 -50 Td (Crop you would like) Tj 0 -50 Td (I can help on) Tj ET
        BT /F1 13 Tf 222 462 Td (Saturdays) Tj 110 0 Td (Wednesdays) Tj 116 0 Td (Sundays) Tj ET
        0.55 G 0.75 w 190 604 350 24 re S 190 554 350 24 re S 190 504 350 24 re S
        200 459 14 14 re S 310 459 14 14 re S 426 459 14 14 re S
        BT /F1 13 Tf 54 392 Td (Signature) Tj ET
        190 386 m 540 386 l S
        BT /F1 13 Tf 54 342 Td (Date) Tj ET
        190 336 m 340 336 l S
        0.45 g BT /F1 10 Tf 54 40 Td (Page 3 of 3) Tj ET
        """;

    /// <summary>The catalogue's entry for the form.</summary>
    private const string Form = "/AcroForm << /Fields [15 0 R 16 0 R 17 0 R 18 0 R 19 0 R 20 0 R] /DR << /Font << /F1 3 0 R >> >> /DA (/F1 13 Tf 0 g) >>";

    /// <summary>The entries of a text field's mark on the page, before its name.</summary>
    private const string TextField = "<< /Type /Annot /Subtype /Widget /FT /Tx /F 4 /P 7 0 R /DA (/F1 13 Tf 0 g)";

    /// <summary>The entries of a tick box, before its name.</summary>
    private const string TickBox = "<< /Type /Annot /Subtype /Widget /FT /Btn /F 4 /P 7 0 R /DA (/ZaDb 0 Tf 0 g) /MK << /CA (4) >> /AP << /N << /Yes 21 0 R /Off 22 0 R >> >>";

    /// <summary>The entries every review comment has, before its kind.</summary>
    private const string Comment = "<< /Type /Annot /F 4 /P 5 0 R /CreationDate (D:20260901093000Z) /M (D:20260901093000Z)";

    /// <summary>Builds the document.</summary>
    /// <returns>The file bytes.</returns>
    public static byte[] Create() => MiniPdf.BuildWithTrailer(
        "/Info 27 0 R",
        $"<< /Type /Catalog /Pages 2 0 R /Lang (en-GB) /ViewerPreferences << /DisplayDocTitle true >> /Outlines 11 0 R {Form} >>",
        "<< /Type /Pages /Count 3 /Kids [5 0 R 6 0 R 7 0 R] >>",
        "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
        "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>",
        Page("8 0 R", "/Annots [23 0 R 24 0 R 25 0 R]"),
        Page("9 0 R", string.Empty),
        Page("10 0 R", "/Annots [15 0 R 16 0 R 17 0 R 18 0 R 19 0 R 20 0 R]"),
        StreamOf(string.Empty, PlanPage),
        StreamOf(string.Empty, MapPage),
        StreamOf(string.Empty, FormPage),
        "<< /Type /Outlines /First 12 0 R /Last 14 0 R /Count 3 >>",
        "<< /Title (Garden Plan for Spring) /Parent 11 0 R /Next 13 0 R /Dest [5 0 R /XYZ 0 792 0] >>",
        "<< /Title (Map of the Beds) /Parent 11 0 R /Prev 12 0 R /Next 14 0 R /Dest [6 0 R /XYZ 0 792 0] >>",
        "<< /Title (Ask for a Plot) /Parent 11 0 R /Prev 13 0 R /Dest [7 0 R /XYZ 0 792 0] >>",
        $"{TextField} /T (name) /TU (Your name) /Rect [191 605 539 627] /V (Sam Rivers) /AP << /N 26 0 R >> >>",
        $"{TextField} /T (telephone) /TU (Telephone) /Rect [191 555 539 577] >>",
        $"{TextField} /T (crop) /TU (Crop you would like) /Rect [191 505 539 527] >>",
        $"{TickBox} /T (saturdays) /TU (Saturdays) /Rect [200 459 214 473] /V /Yes /AS /Yes >>",
        $"{TickBox} /T (wednesdays) /TU (Wednesdays) /Rect [310 459 324 473] /V /Off /AS /Off >>",
        $"{TickBox} /T (sundays) /TU (Sundays) /Rect [426 459 440 473] /V /Off /AS /Off >>",
        StreamOf("/Type /XObject /Subtype /Form /BBox [0 0 14 14]", "0.1 G 2 w 3 7 m 6 3 l 11 11 l S"),
        StreamOf("/Type /XObject /Subtype /Form /BBox [0 0 14 14]", "q Q"),
        $"{Comment} /Subtype /Highlight /T (Robin) /C [1 0.85 0.3] /Rect [54 660 350 676] /QuadPoints [54 676 350 676 54 660 350 660] /Contents (Can we check this date with the council?) >>",
        $"{Comment} /Subtype /Text /T (Alex) /C [0.4 0.75 0.95] /Rect [560 604 580 624] /Name /Note /Contents (The shed key is with me this month.) >>",
        $"{Comment} /Subtype /Square /T (Robin) /C [0.85 0.25 0.25] /BS << /W 2 >> /Rect [352 272 428 392] /Contents (Add two more herb beds?) >>",
        StreamOf("/Type /XObject /Subtype /Form /BBox [0 0 348 22] /Resources << /Font << /F1 3 0 R >> >>", "/Tx BMC q BT 0 g /F1 13 Tf 4 6 Td (Sam Rivers) Tj ET Q EMC"),
        "<< /Title (Garden Plan) /Author (Riverside Community Garden) >>");

    /// <summary>Writes a page.</summary>
    /// <param name="contents">The reference to what is drawn on it.</param>
    /// <param name="entries">More entries.</param>
    /// <returns>The page's object.</returns>
    private static string Page(string contents, string entries) =>
        $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {contents} {entries} >>";

    /// <summary>Writes a stream.</summary>
    /// <param name="entries">The entries before its length.</param>
    /// <param name="data">What it holds.</param>
    /// <returns>The stream's object.</returns>
    private static string StreamOf(string entries, string data) =>
        $"<< {entries} /Length {Encoding.Latin1.GetByteCount(data)} >>\nstream\n{data}\nendstream";
}
