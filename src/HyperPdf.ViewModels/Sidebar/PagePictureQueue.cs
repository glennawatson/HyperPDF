// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPresentation.Controls.Elements;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Concurrency;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>
/// Renders the page list's pictures one at a time off the UI thread, newest request first, and keeps the latest few. Every
/// member is called on the UI thread; only the render runs elsewhere.
/// </summary>
[DebuggerDisplay("PagePictureQueue: {_held.Count} held, {_wanted.Count} wanted")]
public sealed class PagePictureQueue : IDisposable
{
    /// <summary>The most pictures held, which is well above the number of tiles a side panel can show.</summary>
    internal const int Most = 64;

    /// <summary>The tiles of the pages, holding the pictures kept.</summary>
    private readonly Tile[] _tiles;

    /// <summary>Renders the picture of a page, or gives nothing when it cannot or should not be rendered now.</summary>
    private readonly Func<int, ImagePixels?> _render;

    /// <summary>Shows a new list of tiles.</summary>
    private readonly Action<IReadOnlyList<Tile>> _publish;

    /// <summary>The pages waiting for a picture, newest on top.</summary>
    private readonly Stack<int> _wanted = new();

    /// <summary>The pages waiting or rendering, so that each is asked for once.</summary>
    private readonly HashSet<int> _asked = [];

    /// <summary>The pages holding a picture, oldest first.</summary>
    private readonly Queue<int> _held = new(Most + 1);

    /// <summary>Asks for the picture of a page.</summary>
    private readonly Action<int> _ask;

    /// <summary>The render running now.</summary>
    private IDisposable? _running;

    /// <summary>Whether a render is running.</summary>
    private bool _busy;

    /// <summary>Whether the queue has been dropped.</summary>
    private bool _disposed;

    /// <summary>Initializes a new instance of the <see cref="PagePictureQueue"/> class and shows its caption-only tiles.</summary>
    /// <param name="pages">The pages.</param>
    /// <param name="render">Renders the picture of a page, off the UI thread.</param>
    /// <param name="publish">Shows a new list of tiles.</param>
    public PagePictureQueue(ThumbnailItemViewModel[] pages, Func<int, ImagePixels?> render, Action<IReadOnlyList<Tile>> publish)
    {
        ArgumentNullException.ThrowIfNull(pages);
        ArgumentNullException.ThrowIfNull(render);
        ArgumentNullException.ThrowIfNull(publish);
        _render = render;
        _publish = publish;
        _ask = Ask;
        _tiles = new Tile[pages.Length];
        for (var i = 0; i < pages.Length; i++)
        {
            _tiles[i] = new(pages[i].Caption, null);
        }

        Publish();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _disposed = true;
        _wanted.Clear();
        _running?.Dispose();
    }

    /// <summary>Adds a page to the queue unless it is already on it.</summary>
    /// <param name="page">The page.</param>
    private void Ask(int page)
    {
        if (_disposed || !_asked.Add(page))
        {
            return;
        }

        _wanted.Push(page);
        RenderNext();
    }

    /// <summary>Starts the next render when none is running.</summary>
    private void RenderNext()
    {
        if (_busy || _disposed || !_wanted.TryPop(out var page))
        {
            return;
        }

        _busy = true;
        _running?.Dispose();
        _running = Signal.Start(() => _render(page), TaskPoolSequencer.Default)
            .Catch<ImagePixels?, Exception>(static error =>
            {
                ErrorTrace.Write(error);
                return Signal.Return<ImagePixels?>(null);
            })
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .SubscribeSafe(picture => Keep(page, picture), ErrorTrace.Write);
    }

    /// <summary>Puts a picture on its page's tile, drops the oldest beyond the limit, and carries on with the queue.</summary>
    /// <param name="page">The page.</param>
    /// <param name="picture">The picture, or <see langword="null"/> when there is none, which lets the page be asked for again.</param>
    private void Keep(int page, ImagePixels? picture)
    {
        _busy = false;
        _ = _asked.Remove(page);
        if (_disposed)
        {
            return;
        }

        if (picture is not null)
        {
            _tiles[page] = _tiles[page] with { Image = picture };
            _held.Enqueue(page);
            if (_held.Count > Most)
            {
                var oldest = _held.Dequeue();
                _tiles[oldest] = _tiles[oldest] with { Image = null };
            }

            Publish();
        }

        RenderNext();
    }

    /// <summary>Shows the tiles as they are now.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Publish() => _publish(new PageTiles(_tiles, _ask));
}
