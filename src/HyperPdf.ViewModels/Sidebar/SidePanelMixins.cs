// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.Primitives.Extensions;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>Keeps the tab on screen and the window's side panel the same.</summary>
internal static class SidePanelMixins
{
    /// <summary>Keeps the tab on screen and the window's side panel the same.</summary>
    /// <param name="tab">The tab of the open document.</param>
    extension(DocumentTabViewModel tab)
    {
        /// <summary>
        /// Gives the tab the window's side panel when it is selected, and the window what the reader then changes. A tab in the background
        /// follows nothing, so its lists are not read for a panel nobody sees.
        /// </summary>
        /// <returns>The watch.</returns>
        internal MultipleDisposable FollowSidePanel() =>
        [
            tab.WhenChanged(static t => t.IsSelected).Where(static selected => selected).SubscribeSafe(_ => tab.TakeSidePanel(), ErrorTrace.Write),
            Signal.Merge(
                tab.SidePanel.WhenChanged(static panel => panel.IsShown).Skip(1).AsSignal(),
                tab.SidePanel.WhenChanged(static panel => panel.Mode).Skip(1).AsSignal())
                .Where(_ => tab.IsSelected).SubscribeSafe(_ => tab.TakeSidePanel(), ErrorTrace.Write),
            tab.WhenChanged(static t => t.SidebarVisible).Skip(1).Where(_ => tab.SharesSidePanel()).SubscribeSafe(shown => tab.SidePanel.IsShown = shown, ErrorTrace.Write),
            tab.WhenChanged(static t => t.SidebarMode).Skip(1).Where(_ => tab.SharesSidePanel()).SubscribeSafe(mode => tab.SidePanel.Mode = mode, ErrorTrace.Write),
        ];

        /// <summary>Shows the pages in this tab's panel when the document has nothing for the list chosen. The window keeps the choice for the other documents.</summary>
        internal void ShowPagesInstead()
        {
            var kept = tab.KeepsOwnPanel;
            tab.KeepsOwnPanel = true;
            tab.SidebarMode = SidebarMode.Thumbnails;
            tab.KeepsOwnPanel = kept;
        }

        /// <summary>Gives the tab the window's side panel. Reading and presenting keep it put away.</summary>
        internal void TakeSidePanel()
        {
            var kept = tab.KeepsOwnPanel;
            tab.KeepsOwnPanel = true;
            tab.SidebarVisible = tab is { IsReading: false, IsPresenting: false } && tab.SidePanel.IsShown;
            tab.ShowList(tab.IsLoaded && tab.LacksList(tab.SidePanel.Mode) ? SidebarMode.Thumbnails : tab.SidePanel.Mode);
            tab.KeepsOwnPanel = kept;
        }

        /// <summary>Shows a list, unless it is the one shown.</summary>
        /// <param name="mode">The list.</param>
        private void ShowList(SidebarMode mode)
        {
            // Setting the list, even to the same one, tells the followers of every Is...Mode property.
            if (tab.SidebarMode == mode)
            {
                return;
            }

            tab.SidebarMode = mode;
        }

        /// <summary>Determines whether the document has nothing for a list, whose button is then not shown.</summary>
        /// <param name="mode">The list.</param>
        /// <returns><see langword="true"/> for the layers, parts or media of a document with none.</returns>
        private bool LacksList(SidebarMode mode) => mode switch
        {
            SidebarMode.Layers => !tab.Layers.HasLayers,
            SidebarMode.Parts => !tab.Parts.HasStructure,
            SidebarMode.Media => !tab.Media.HasMedia,
            _ => false,
        };

        /// <summary>Determines whether a change to the tab's panel is the reader's, and so the window's.</summary>
        /// <returns><see langword="true"/> for the tab on screen, unless its panel is put away to read or present.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool SharesSidePanel() => tab is { IsSelected: true, KeepsOwnPanel: false, IsReading: false, IsPresenting: false };
    }
}
