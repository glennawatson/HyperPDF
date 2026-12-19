// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPresentation.Controls.Sheets;
using HyperPresentation.Windowing.Windows;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Gives a tab the keys pressed on its pages before the page view scrolls with them, and stops the pages scrolling by themselves at a press.</summary>
/// <param name="tab">The tab.</param>
internal sealed class PageKeyOverlay(DocumentTabViewModel tab) : ISheetOverlay
{
    /// <inheritdoc/>
    public bool Handle(in WindowEvent windowEvent, in SheetPoint point)
    {
        if (windowEvent.Kind == WindowEventKind.KeyDown)
        {
            return PageKeys.Handle(tab, windowEvent.Key, windowEvent.Held);
        }

        if (windowEvent.Kind != WindowEventKind.PointerDown || !tab.PageTools.IsAutoScrolling)
        {
            return false;
        }

        tab.PageTools.IsAutoScrolling = false;
        return true;
    }
}
