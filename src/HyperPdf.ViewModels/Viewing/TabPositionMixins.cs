// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Moves a tab to pages, places and earlier positions.</summary>
internal static class TabPositionMixins
{
    /// <summary>Moves a tab to pages, places and earlier positions.</summary>
    /// <param name="tab">The tab of the open document.</param>
    extension(DocumentTabViewModel tab)
    {
        /// <summary>
        /// Follows the current page: updates the page box, shows its separation and checks for repairs. Forms and layers
        /// follow the page themselves, and the thumbnail follows once the page settles.
        /// </summary>
        /// <param name="pageIndex">The current page.</param>
        internal void FollowCurrentPage(int pageIndex)
        {
            tab.PageEntry = tab.GetPageDisplay(pageIndex);
            tab.Separations.ShowPage(pageIndex);
            tab.CheckRepairsOfOpenDocument();
        }

        /// <summary>
        /// Selects the thumbnail of the page the reader has settled on. Selecting it scrolls the strip, which rebuilds the strip's
        /// items after a long jump, so a fast scroll or scrollbar drag, which changes the page every few milliseconds, waits.
        /// </summary>
        /// <param name="pageIndex">The page.</param>
        internal void SelectThumbnailOf(int pageIndex)
        {
            tab.SelectedThumbnail = pageIndex >= 0 && pageIndex < tab.Thumbnails.Length ? tab.Thumbnails[pageIndex] : null;
            tab.PagesInUse?.Follow(tab.SelectedThumbnail);
        }

        /// <summary>Publishes whether Back and Forward have somewhere to go.</summary>
        internal void UpdateHistoryState()
        {
            tab.CanGoBack = tab.History.CanGoBack;
            tab.CanGoForward = tab.History.CanGoForward;
        }
    }
}
