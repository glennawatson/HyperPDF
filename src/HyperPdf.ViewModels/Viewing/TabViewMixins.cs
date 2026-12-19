// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdf.Core.Forms;
using HyperPdf.Core.Layout;
using HyperPdf.Core.Rendering;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Puts a tab into and out of its reading and presenting views, and sets how its pages look.</summary>
internal static class TabViewMixins
{
    /// <summary>Puts a tab into and out of its reading and presenting views, and sets how its pages look.</summary>
    /// <param name="tab">The tab of the open document.</param>
    extension(DocumentTabViewModel tab)
    {
        /// <summary>Applies a new tint over fillable form fields to the open document and draws its pages again.</summary>
        /// <param name="highlight">The tint.</param>
        internal void ApplyFormHighlight(FormHighlight highlight)
        {
            if (!tab.IsLoaded || tab.TryGetDocument() is not { } document || DocumentFeature<IFormHighlight>.Get(document) is not { } tinted || tinted.Highlight == highlight)
            {
                return;
            }

            tinted.Highlight = highlight;
            TabTiles.InvalidateBoth(tab.RenderHub, tab.Source.Id);
        }

        /// <summary>Applies new page sharpness choices to the open document and draws its pages again.</summary>
        /// <param name="sharpness">The choices.</param>
        internal void ApplyRenderSharpness(RenderSharpness sharpness)
        {
            if (!tab.IsLoaded || tab.TryGetDocument() is not { } document || DocumentFeature<IRenderSharpness>.Get(document) is not { } sharp || sharp.Sharpness == sharpness)
            {
                return;
            }

            sharp.Sharpness = sharpness;
            TabTiles.InvalidateBoth(tab.RenderHub, tab.Source.Id);
        }

        /// <summary>Shows the bookmarks of an edited document without moving the reader.</summary>
        /// <param name="items">The rebuilt entries.</param>
        /// <param name="selectId">The object number of the entry to select, or 0 for none.</param>
        internal void ShowEditedOutline(OutlineItemViewModel[] items, int selectId)
        {
            tab.KeepingOutlineSelection = true;
            tab.Outline = items;
            tab.SelectedOutlineItem = OutlineItemViewModel.Find(items, selectId);
            tab.KeepingOutlineSelection = false;
            tab.HasUnsavedChanges = tab.Source.HasUnsavedChanges;
        }

        /// <summary>Turns read mode on or off, putting the sidebar away and bringing it back as it was.</summary>
        /// <param name="reading">Whether to read.</param>
        internal void SetReading(bool reading)
        {
            if (reading == tab.IsReading)
            {
                return;
            }

            if (reading)
            {
                tab.SidebarBeforeReading = tab.SidebarVisible;
                tab.SidebarVisible = false;
                tab.IsReading = true;
                return;
            }

            tab.IsReading = false;
            tab.SidebarVisible = tab.SidebarBeforeReading;
        }

        /// <summary>Starts or ends presenting, keeping the tab's own view to restore afterwards.</summary>
        /// <param name="presenting">Whether to present.</param>
        internal void SetPresenting(bool presenting)
        {
            if (presenting == tab.IsPresenting)
            {
                return;
            }

            if (presenting)
            {
                tab.BeforePresenting = new(tab.ZoomMode, tab.Zoom, tab.IsPageByPage, tab.SidebarVisible);
                tab.SidebarVisible = false;
                tab.IsPageByPage = true;
                tab.ZoomMode = ZoomMode.FitPage;
                tab.IsPresenting = true;

                // The presentation turns its own pages when the document asks for timed turning.
                _ = tab.PagePresentation;
                return;
            }

            tab.IsPresenting = false;
            tab.BeforePresenting.Restore(tab);
        }

        /// <summary>Switches the sidebar panel when a toggle is checked.</summary>
        /// <param name="isChecked">Whether the toggle is checked.</param>
        /// <param name="mode">The panel.</param>
        internal void SetSidebarMode(bool isChecked, SidebarMode mode)
        {
            if (isChecked)
            {
                tab.SidebarMode = mode;
            }
        }
    }
}
