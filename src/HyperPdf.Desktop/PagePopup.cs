// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.ViewModels.Services;
using HyperPresentation.Controls.Elements;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;

namespace HyperPdf.Desktop;

/// <summary>Opens a pop-up over the pages, beside the pointer, for as long as something about them is open.</summary>
public static class PagePopup
{
    /// <summary>Follows whether the pop-up is wanted, opening and closing it.</summary>
    /// <param name="wanted">Whether it is wanted.</param>
    /// <param name="pages">The element the pop-up belongs to, which finds its window.</param>
    /// <param name="make">Makes the pop-up each time it opens.</param>
    /// <returns>The watch, which closes the pop-up when disposed.</returns>
    public static IDisposable Follow(IObservable<bool> wanted, IElement pages, Func<PagePopupContent> make)
    {
        ArgumentNullException.ThrowIfNull(wanted);
        ArgumentNullException.ThrowIfNull(pages);
        ArgumentNullException.ThrowIfNull(make);
        var shown = new MultipleDisposable();
        var watch = wanted
            .DistinctUntilChanged()
            .SubscribeSafe(
                open =>
                {
                    shown.Clear();
                    if (open && ElementChanges.Owner(pages) is { } host)
                    {
                        Open(host, make(), shown);
                    }
                },
                ErrorTrace.Write);
        return new MultipleDisposable { watch, shown };
    }

    /// <summary>Opens the pop-up where the pointer is.</summary>
    /// <param name="host">The window.</param>
    /// <param name="content">The pop-up.</param>
    /// <param name="shown">Holds what closes it.</param>
    private static void Open(ElementHost host, PagePopupContent content, MultipleDisposable shown)
    {
        shown.Add(content.Bindings);

        // A press outside or Escape closes the pop-up, and what it showed is then put away.
        shown.Add(content.Popover.Closed.SubscribeSafe(_ => content.Dismiss(), ErrorTrace.Write));
        host.ShowPopover(content.Popover, host.PointerAt);
        shown.Add(Scope.Create(new OpenPopup(host, content.Popover), static popup => popup.Close()));
    }

    /// <summary>A pop-up that is open.</summary>
    /// <param name="Host">The window it is open in.</param>
    /// <param name="Popover">The pop-up.</param>
    private sealed record OpenPopup(ElementHost Host, Popover Popover)
    {
        /// <summary>Closes the pop-up if it is still the one open.</summary>
        public void Close()
        {
            if (Host.Popup != Popover)
            {
                return;
            }

            Host.ClosePopover();
        }
    }
}
