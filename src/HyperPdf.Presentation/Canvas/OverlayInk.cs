// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Presentation.Canvas;

/// <summary>Which pen or brush a mark drawn over the pages uses, so the toolkit alone decides what each looks like.</summary>
public enum OverlayInk
{
    /// <summary>The thin dark ink of shapes and strokes being drawn.</summary>
    Stroke = 0,

    /// <summary>The colour that outlines the current search hit; nothing is drawn where the toolkit has none.</summary>
    Hit = 1,

    /// <summary>The colour that outlines the current search hit, or the stroke ink where there is none.</summary>
    HitOrStroke = 2,

    /// <summary>The dashed outline of a place on a printed form that can be written on.</summary>
    Suggestion = 3,

    /// <summary>The outline of a place to write that the pointer is over.</summary>
    HoveredSuggestion = 4,

    /// <summary>The ring around the form field with the keyboard focus.</summary>
    FocusRing = 5,

    /// <summary>The fill of the text caret; nothing is drawn where the toolkit has none.</summary>
    Caret = 6,

    /// <summary>A subdued line in the page layout grid.</summary>
    LayoutGrid = 7,

    /// <summary>A manually placed reference line.</summary>
    LayoutGuide = 8,

    /// <summary>A tick or label on a page ruler.</summary>
    LayoutRuler = 9,
}
