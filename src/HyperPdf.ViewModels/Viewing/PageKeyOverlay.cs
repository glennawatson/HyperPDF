// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPresentation.Controls.Sheets;
using HyperPresentation.Windowing.Windows;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Gives a tab the keys pressed on its pages before the page view scrolls with them, and stops the pages scrolling by themselves at a press.</summary>
/// <param name="tab">The tab.</param>
internal sealed class PageKeyOverlay(DocumentTabViewModel tab) : ISheetOverlay
{
    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool KeyDown(in KeyInput key) => PageKeys.Handle(tab, key.Key, key.Held);

    /// <inheritdoc/>
    public bool PointerDown(in PointerInput pointer, in SheetPoint point)
    {
        if (!tab.PageTools.IsAutoScrolling)
        {
            return false;
        }

        tab.PageTools.IsAutoScrolling = false;
        return true;
    }
}
