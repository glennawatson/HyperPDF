// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Desktop.Views;
using HyperPdf.ViewModels;
using HyperPdf.ViewModels.Services;
using HyperPdf.ViewModels.Viewing;
using HyperPresentation.Controls.Elements;
using Microsoft.Extensions.Logging.Abstractions;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;

namespace HyperPdf.Desktop;

/// <summary>Shows a picture of a document's page while the pointer rests on the header of a tab that is not shown.</summary>
public static class TabPreviews
{
    /// <summary>Follows the pointer over the tab headers.</summary>
    /// <param name="tabs">The tabs.</param>
    /// <param name="main">The window's view model.</param>
    /// <returns>The watch, which closes the preview when disposed.</returns>
    public static IDisposable Follow(TabView tabs, MainViewModel main)
    {
        ArgumentNullException.ThrowIfNull(tabs);
        ArgumentNullException.ThrowIfNull(main);
        var shown = new MultipleDisposable();
        var watch = tabs.HoveredTabChanged.SubscribeSafe(
            hover =>
            {
                shown.Clear();
                if ((uint)hover.Index < (uint)main.Tabs.Count && Open(tabs, main.Tabs[hover.Index], main.SelectedTab, hover) is { } preview)
                {
                    shown.Add(preview);
                }
            },
            ErrorTrace.Write);
        return new MultipleDisposable { watch, shown };
    }

    /// <summary>Opens the preview of a tab under its header.</summary>
    /// <param name="tabs">The tabs.</param>
    /// <param name="tab">The tab under the pointer.</param>
    /// <param name="selected">The tab shown, whose page is already in view.</param>
    /// <param name="hover">Where the header is.</param>
    /// <returns>What closes the preview, or <see langword="null"/> when none is shown.</returns>
    private static MultipleDisposable? Open(TabView tabs, DocumentTabViewModel tab, DocumentTabViewModel? selected, in TabHover hover)
    {
        if (tab == selected || ElementChanges.Owner(tabs) is not { } host)
        {
            return null;
        }

        tab.PreparePreview();
        var view = new TabPreviewView();
        var card = view.Content;
        var subscriptions = new MultipleDisposable { view.Bind(tab, NullLogger.Instance) };
        host.ShowPopover(card, hover.Bounds);
        subscriptions.Add(Scope.Create(new OpenPreview(host, card, tab), static preview => preview.Close()));
        return subscriptions;
    }

    /// <summary>A preview that is open.</summary>
    /// <param name="Host">The window it is open in.</param>
    /// <param name="Card">The preview.</param>
    /// <param name="Tab">The tab previewed.</param>
    private sealed record OpenPreview(ElementHost Host, Popover Card, DocumentTabViewModel Tab)
    {
        /// <summary>Closes the preview and lets its picture go.</summary>
        public void Close()
        {
            if (Host.HoverCard == Card)
            {
                Host.CloseHoverCard();
            }

            Tab.EndPreview();
        }
    }
}
