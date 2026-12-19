// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Rendering;
using HyperPdf.ViewModels.Sidebar;
using HyperPresentation.Controls.Elements;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>The page thumbnails of the side panel and their pictures.</summary>
public sealed partial class DocumentTabViewModel
{
    /// <summary>The renderer of the page list's pictures, for the pages and tone shown now.</summary>
    private PagePictureQueue? _pagePictures;

    /// <summary>The renderer of the hover preview's picture, while a preview is shown.</summary>
    private PagePictureQueue? _previewPictures;

    /// <summary>Gets the picture of the hover preview, or <see langword="null"/> until it is rendered.</summary>
    [Reactive]
    public partial ImagePixels? PreviewImage { get; private set; }

    /// <summary>Gets the page thumbnails.</summary>
    [Reactive]
    public partial ThumbnailItemViewModel[] Thumbnails { get; private set; } = [];

    /// <summary>Gets or sets the selected thumbnail; selecting one scrolls to its page.</summary>
    [Reactive]
    public partial ThumbnailItemViewModel? SelectedThumbnail { get; set; }

    /// <summary>Gets the tiles of the page list, one per page.</summary>
    [Reactive]
    public partial IReadOnlyList<Tile> PageTiles { get; private set; } = [];

    /// <summary>Gets or sets the page chosen in the page list, or -1.</summary>
    public int SelectedPageTile
    {
        get => SelectedThumbnail?.PageIndex ?? -1;
        set
        {
            if (value < 0 || value >= Thumbnails.Length)
            {
                return;
            }

            SelectedThumbnail = Thumbnails[value];
        }
    }

    /// <summary>
    /// Gets the hover preview ready: the page the tab is on, its picture and its caption. A tab whose document has not been read yet,
    /// as after a restart, has neither, and its preview gives the document's name alone.
    /// </summary>
    public void PreparePreview()
    {
        EndPreview();
        if (CurrentPageIndex >= Thumbnails.Length)
        {
            return;
        }

        var page = CurrentPageIndex;
        var tone = PageTone;
        PreviewPageIndex = page;
        PreviewCaption = UiText.Format("Page {0} of {1}", page + 1, Thumbnails.Length);
        _previewPictures = new(
            Thumbnails,
            asked => TryGetDocument() is { } document ? PagePictureRender.Render(document, asked, tone, SelectedWorkToken) : null,
            tiles => PreviewImage = tiles[page].Image);
    }

    /// <summary>Lets the hover preview's picture go.</summary>
    public void EndPreview()
    {
        _previewPictures?.Dispose();
        _previewPictures = null;
        PreviewImage = null;
        PreviewCaption = string.Empty;
    }

    /// <summary>
    /// Keeps the page list's tiles in step with the pages, the page tone and whether the tab is shown. A tab that is not shown
    /// holds no pictures.
    /// </summary>
    /// <returns>The subscriptions.</returns>
    private MultipleDisposable FollowPagePictures()
    {
        var subscriptions = new MultipleDisposable { Scope.Create(this, static tab => tab._pagePictures?.Dispose()) };
        subscriptions.Add(
            this.WhenChanged(static t => t.SelectedThumbnail)
                .SubscribeSafe(_ => this.RaisePropertyChanged(nameof(SelectedPageTile)), ErrorTrace.Write));
        subscriptions.Add(
            this.WhenChanged(static t => t.Thumbnails, static t => t.PageTone, static t => t.IsSelected, static (pages, tone, shown) => new PageListAsk(pages, tone, shown))
                .SubscribeSafe(
                    ask =>
                    {
                        _pagePictures?.Dispose();
                        _pagePictures = MakePictureQueue(ask);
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
            page => shown && TryGetDocument() is { } document ? PagePictureRender.Render(document, page, tone, SelectedWorkToken) : null,
            tiles => PageTiles = tiles);
    }

    /// <summary>What the page list shows.</summary>
    /// <param name="Pages">The pages.</param>
    /// <param name="Tone">The page tone.</param>
    /// <param name="Shown">Whether the window shows the tab.</param>
    private readonly record struct PageListAsk(ThumbnailItemViewModel[] Pages, PageTone Tone, bool Shown);
}
