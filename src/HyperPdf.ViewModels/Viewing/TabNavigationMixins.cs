// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPdf.ViewModels.Services;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Takes a tab to a page, a link or an area.</summary>
internal static class TabNavigationMixins
{
    /// <summary>Takes a tab to a page, a link or an area.</summary>
    /// <param name="tab">The tab of the open document.</param>
    extension(DocumentTabViewModel tab)
    {
        /// <summary>Scrolls to a page.</summary>
        /// <param name="pageIndex">The zero based page.</param>
        internal void GoToPage(int pageIndex)
        {
            if (tab.PageCount == 0)
            {
                return;
            }

            tab.NavigateTo(Math.Clamp(pageIndex, 0, tab.PageCount - 1), null, 0);
        }

        /// <summary>Follows a link or outline target.</summary>
        /// <param name="target">The target.</param>
        internal void Navigate(in LinkTarget target)
        {
            switch (target.Kind)
            {
                case LinkTargetKind.Page:
                    {
                        var area = target.Location is { } point ? new PageRect(point.X, point.Y, 0, 0) : (PageRect?)null;
                        tab.NavigateTo(target.PageIndex, area, 0);
                        break;
                    }

                case LinkTargetKind.Uri when Uri.TryCreate(target.Uri, UriKind.Absolute, out var uri):
                    {
                        // The handler finishes once the desktop has the link, so the subscription ends by itself.
                        _ = tab.OpenLinkInteraction.WhenHandled(uri).SubscribeSafeErrors(ErrorTrace.Write);
                        break;
                    }

                case LinkTargetKind.OtherDocument or LinkTargetKind.LaunchFile or LinkTargetKind.EmbeddedDocument:
                    {
                        tab.Links.NavigateToFile(target);
                        break;
                    }

                case LinkTargetKind.AttachedFile:
                    {
                        _ = tab.Attachments.Reveal(target);
                        break;
                    }

                default:
                    {
                        break;
                    }
            }
        }

        /// <summary>Records the current position in history and moves <see cref="DocumentTabViewModel.Destination"/> to a new place, which the pages scroll to.</summary>
        /// <param name="pageIndex">The zero based destination page.</param>
        /// <param name="target">An area of the page to bring into view, or <see langword="null"/> for the top of the page.</param>
        /// <param name="offsetFraction">The vertical position within the page from 0 to 1, used when <paramref name="target"/> is null.</param>
        internal void NavigateTo(int pageIndex, PageRect? target, double offsetFraction)
        {
            tab.History.Push(tab.Position);
            tab.UpdateHistoryState();
            tab.Destination = tab.Destination.Next(pageIndex, target, offsetFraction);
        }

        /// <summary>Shows a page as a step through the document, such as the next page, without adding it to Back history.</summary>
        /// <param name="pageIndex">The page.</param>
        internal void ShowPage(int pageIndex)
        {
            if (tab.PageCount == 0)
            {
                return;
            }

            tab.Destination = tab.Destination.Next(Math.Clamp(pageIndex, 0, tab.PageCount - 1), null, 0);
        }

        /// <summary>Scrolls an area of a page into view without adding it to Back history, for example a mark being placed.</summary>
        /// <param name="pageIndex">The page.</param>
        /// <param name="area">The area, in page space.</param>
        internal void ShowArea(int pageIndex, PageRect area)
        {
            if ((uint)pageIndex < (uint)tab.PageCount)
            {
                tab.Destination = tab.Destination.Next(pageIndex, area, 0);
            }
        }

        /// <summary>Goes to the thumbnail or bookmark picked, unless it was selected to follow the page shown or as part of an edit.</summary>
        /// <returns>The subscriptions.</returns>
        internal MultipleDisposable FollowPicks() =>
        [
            tab.WhenChanged(static x => x.SelectedThumbnail).Skip(1).KeepNotNull()
                .WhereWith(tab, static (tab, thumbnail) => thumbnail.PageIndex != tab.CurrentPageIndex)
                .SubscribeSafe(thumbnail => tab.GoToPage(thumbnail.PageIndex), ErrorTrace.Write),
            tab.WhenChanged(static x => x.SelectedOutlineItem).Skip(1).KeepNotNull()
                .WhereWith(tab, static (tab, _) => !tab.KeepingOutlineSelection)
                .SubscribeSafe(item => tab.Navigate(item.Target), ErrorTrace.Write),
        ];
    }
}
