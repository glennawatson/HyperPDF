// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Rendering;
using HyperPresentation.Controls.Sheets;

namespace HyperPdf.ViewModels.Rendering;

/// <summary>Gives the page view and the page pictures the paper and ink the comfort settings choose.</summary>
public static class PageToneValues
{
    /// <summary>Gets the sheet tone of a page tone: the same paper and ink, or none for pages shown as they are.</summary>
    /// <param name="tone">The page tone.</param>
    /// <returns>The sheet tone.</returns>
    public static SheetTone ToSheetTone(PageTone tone) =>
        tone is null || tone.IsIdentity ? SheetTone.None : new(tone.Paper, tone.Ink);
}
