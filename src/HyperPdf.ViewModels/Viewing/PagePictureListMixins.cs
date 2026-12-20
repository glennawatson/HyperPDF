// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Rendering;
using HyperPdf.ViewModels.Sidebar;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Draws the small pictures of the pages.</summary>
internal static class PagePictureListMixins
{
    /// <summary>Draws the small pictures of the pages.</summary>
    /// <param name="tab">The tab of the open document.</param>
    extension(DocumentTabViewModel tab)
    {
        /// <summary>
        /// Keeps the page list's tiles in step with the pages, the page tone and whether the tab is shown. A tab that is not shown
        /// holds no pictures.
        /// </summary>
        /// <returns>The subscriptions.</returns>
        internal MultipleDisposable FollowPagePictures()
        {
            var subscriptions = new MultipleDisposable { Scope.Create(tab, static tab => tab.PagePictures?.Dispose()) };
            subscriptions.Add(
                tab.WhenChanged(static t => t.SelectedThumbnail)
                    .SubscribeSafe(_ => tab.RaisePropertyChanged(nameof(tab.SelectedPageTile)), ErrorTrace.Write));
            subscriptions.Add(
                tab.WhenChanged(static t => t.Thumbnails, static t => t.PageTone, static t => t.IsSelected, static (pages, tone, shown) => new PageListAsk(pages, tone, shown))
                    .SubscribeSafe(
                        ask =>
                        {
                            tab.PagePictures?.Dispose();
                            tab.PagePictures = tab.MakePictureQueue(ask);
                        },
                        ErrorTrace.Write));
            return subscriptions;
        }

        /// <summary>Shows the tiles for what the page list asks now.</summary>
        /// <param name="ask">The pages, the tone and whether the tab is shown.</param>
        /// <returns>The queue that renders their pictures.</returns>
        private PagePictureQueue MakePictureQueue(PageListAsk ask)
        {
            var tone = ask.Tone;
            var shown = ask.Shown;
            return new(
                ask.Pages,
                page => shown && tab.TryGetDocument() is { } document ? PagePictureRender.Render(document, page, tone, tab.SelectedWorkToken) : null,
                tiles => tab.PageTiles = tiles);
        }
    }
}
