// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Geometry;
using HyperPdf.ViewModels.Services;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Core.Layout;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;

namespace HyperPdf.Desktop;

/// <summary>Opens a pop-up over the pages for as long as something about them is open.</summary>
internal static class PagePopup
{
    /// <summary>Follows what the pop-up is for, opening it for each one and closing it when there is none.</summary>
    /// <param name="subject">What it is for, or <see langword="null"/> when it is not wanted.</param>
    /// <param name="pages">The element the pop-up belongs to, which finds its window.</param>
    /// <param name="make">Makes the pop-up each time it opens.</param>
    /// <returns>The watch, which closes the pop-up when disposed.</returns>
    internal static IDisposable Follow(IObservable<object?> subject, IElement pages, Func<PagePopupContent> make)
    {
        var shown = new MultipleDisposable();
        var watch = subject
            .DistinctUntilChanged()
            .SubscribeSafe(
                open =>
                {
                    shown.Clear();
                    if (open is not null && ElementChanges.Owner(pages) is { } host)
                    {
                        Open(host, make(), shown);
                    }
                },
                ErrorTrace.Write);
        return new MultipleDisposable { watch, shown };
    }

    /// <summary>Gets where a box on a page is in the window now.</summary>
    /// <param name="pages">The pages.</param>
    /// <param name="page">The zero based page index.</param>
    /// <param name="bounds">The box, in page space.</param>
    /// <returns>The place.</returns>
    internal static LayoutRect PlaceOf(SheetView pages, int page, in PageRect bounds)
    {
        var place = ElementSheets.PlaceOf(pages, page);
        return new(
            place.Bounds.X + (bounds.Left * place.Scale),
            place.Bounds.Y + (bounds.Top * place.Scale),
            bounds.Width * place.Scale,
            bounds.Height * place.Scale);
    }

    /// <summary>Opens the pop-up at its place, or where the pointer is.</summary>
    /// <param name="host">The window.</param>
    /// <param name="content">The pop-up.</param>
    /// <param name="shown">Holds what closes it.</param>
    private static void Open(ElementHost host, PagePopupContent content, MultipleDisposable shown)
    {
        shown.Add(content.Bindings);

        // A press outside or Escape closes the pop-up, and what it showed is then put away.
        shown.Add(content.Popover.Dismissed.SubscribeSafe(content.Dismiss, ErrorTrace.Write));
        host.ShowPopover(content.Popover, content.Anchor ?? host.PointerAt);
        shown.Add(Scope.Create(new OpenPopup(host, content.Popover), static popup => popup.Close()));
    }

    /// <summary>A pop-up that is open.</summary>
    /// <param name="Host">The window it is open in.</param>
    /// <param name="Popover">The pop-up.</param>
    private sealed record OpenPopup(ElementHost Host, Popover Popover)
    {
        /// <summary>Closes the pop-up if it is still the one open.</summary>
        internal void Close()
        {
            if (Host.Popup != Popover)
            {
                return;
            }

            Host.ClosePopover();
        }
    }
}
