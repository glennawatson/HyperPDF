// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.ViewModels.Markup;
using HyperPresentation.Controls.Sheets;

namespace HyperPdf.Desktop.Views;

/// <summary>Gives the page view what a drag does for the page tool chosen.</summary>
public static class PageToolValues
{
    /// <summary>Gets what a drag does: the hand moves the pages, and every other tool chooses a span over them.</summary>
    /// <param name="tool">The page tool.</param>
    /// <returns>The pointer mode.</returns>
    public static SheetPointerMode PointerModeOf(PageTool tool) => tool == PageTool.Hand ? SheetPointerMode.Pan : SheetPointerMode.Choose;
}
