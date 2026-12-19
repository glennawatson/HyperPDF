// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Reading;
using HyperPdf.ViewModels.Services;
using HyperPresentation.Controls.Blocks;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.ViewModels.Reading;

/// <summary>
/// Focus Mode's one column of text: every page's paragraphs in order, under the page's label when there is more than one page. Pages are read one after another as the reader nears
/// them, so a long document is not read through before anything shows. Everything but loading a group is used on the main
/// thread; a group is taken from a snapshot, so the list may load it from any thread.
/// </summary>
[DebuggerDisplay("FocusColumn: {Count} blocks, {PagesRead} of {PageCount} pages read")]
public sealed class FocusColumn : IChangingBlockSource, IDisposable
{
    /// <summary>The blocks the list loads together.</summary>
    private const int BlocksInGroup = 64;

    /// <summary>The blocks kept read ahead of the one at the top, which covers more than a screen.</summary>
    private const int BlocksAhead = 48;

    /// <summary>The heading level of the words that say where a page starts, the quietest there is, so they never outdo the document's own headings.</summary>
    private const int PageHeadingLevel = 6;

    /// <summary>The pages read beyond the one asked for.</summary>
    private const int PagesAhead = 1;

    /// <summary>How many times a page is asked for again before the document is taken to have no text to read.</summary>
    private const int MaxRetries = 20;

    /// <summary>How long to wait before asking again for a page whose document is not ready.</summary>
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(50);

    /// <summary>The pages, in order.</summary>
    private readonly FocusPageViewModel[] _pages;

    /// <summary>The paragraphs read so far.</summary>
    private readonly List<FocusBlockViewModel> _blocks = [];

    /// <summary>Where each read page's paragraphs start.</summary>
    private readonly int[] _starts;

    /// <summary>Reports what was added.</summary>
    private readonly Signal<BlockChange> _changes = new();

    /// <summary>Reports each page read.</summary>
    private readonly Signal<int> _read = new();

    /// <summary>The reads in progress.</summary>
    private readonly MultipleDisposable _loads = [];

    /// <summary>The text of the paragraphs, replaced whole when paragraphs are added.</summary>
    private TextBlock[] _text = [];

    /// <summary>The furthest page asked for.</summary>
    private int _wanted = -1;

    /// <summary>The block at the top of the view.</summary>
    private int _top;

    /// <summary>Whether a page is being read.</summary>
    private bool _reading;

    /// <summary>How many times the page being read was asked for again.</summary>
    private int _retries;

    /// <summary>Whether the document gave no text after being asked again, so later pages are not waited for.</summary>
    private bool _gaveUp;

    /// <summary>Initializes a new instance of the <see cref="FocusColumn"/> class.</summary>
    /// <param name="pages">The pages, in order.</param>
    public FocusColumn(FocusPageViewModel[] pages)
    {
        ArgumentNullException.ThrowIfNull(pages);
        _pages = pages;
        _starts = new int[pages.Length];
    }

    /// <inheritdoc/>
    public IObservable<BlockChange> Changes => _changes;

    /// <summary>Gets each page read, by its number from zero, after its paragraphs were added.</summary>
    public IObservable<int> PageRead => _read;

    /// <inheritdoc/>
    public int Count => _text.Length;

    /// <inheritdoc/>
    public int GroupSize => BlocksInGroup;

    /// <summary>Gets a value indicating whether the document gave no text after being asked again, so its pages were taken to be empty.</summary>
    public bool GaveUp => _gaveUp;

    /// <summary>Gets the number of pages read.</summary>
    public int PagesRead { get; private set; }

    /// <summary>Gets the number of pages.</summary>
    public int PageCount => _pages.Length;

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<TextBlock>> LoadAsync(int group, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var text = _text;
        var first = (long)group * BlocksInGroup;
        var count = group < 0 ? 0 : (int)Math.Clamp(text.Length - first, 0, BlocksInGroup);
        return ValueTask.FromResult<IReadOnlyList<TextBlock>>(count == 0 ? [] : new ArraySegment<TextBlock>(text, (int)first, count));
    }

    /// <summary>Gets a paragraph.</summary>
    /// <param name="index">Its place in the column.</param>
    /// <returns>The paragraph, or <see langword="null"/> when there is none there.</returns>
    public FocusBlockViewModel? BlockAt(int index) => (uint)index < (uint)_blocks.Count ? _blocks[index] : null;

    /// <summary>Gets where a page's paragraphs start.</summary>
    /// <param name="pageIndex">The page.</param>
    /// <returns>The place in the column, or -1 while the page is not read.</returns>
    public int StartOf(int pageIndex) => (uint)pageIndex < (uint)PagesRead ? Math.Min(_starts[pageIndex], Math.Max(0, _blocks.Count - 1)) : -1;

    /// <summary>Reads on until a page and the one after it are read.</summary>
    /// <param name="pageIndex">The page.</param>
    public void ReadThrough(int pageIndex)
    {
        _wanted = Math.Max(_wanted, Math.Min(_pages.Length - 1, pageIndex + PagesAhead));
        ReadNext();
    }

    /// <summary>Takes note of the block at the top of the view, and reads on when the end comes near.</summary>
    /// <param name="index">The block.</param>
    public void ReachedBlock(int index)
    {
        _top = Math.Max(0, index);
        ReadNext();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _loads.Dispose();
        _changes.Dispose();
        _read.Dispose();
    }

    /// <summary>Makes the words that say where a page starts. Reading aloud from them starts at the page's first paragraph.</summary>
    /// <param name="page">The page.</param>
    /// <param name="opening">The page's first paragraph.</param>
    /// <returns>The heading.</returns>
    private static FocusBlockViewModel PageHeading(FocusPageViewModel page, FocusBlockViewModel opening) =>
        new(page.PageIndex, new(ReadingBlockKind.Heading, page.Label, [opening.FirstCharacter], opening.Bounds, 0) { Level = PageHeadingLevel }, opening.Offset);

    /// <summary>Reads the next page when one is asked for or the end is near.</summary>
    private void ReadNext()
    {
        if (_reading || PagesRead >= _pages.Length || (PagesRead > _wanted && _blocks.Count - _top >= BlocksAhead))
        {
            return;
        }

        _reading = true;
        var page = _pages[PagesRead];
        _loads.Add(page.Load().SubscribeSafe(_ => Add(page), ErrorTrace.Write));
    }

    /// <summary>Adds a page's paragraphs to the column and carries on reading.</summary>
    /// <param name="page">The page read.</param>
    private void Add(FocusPageViewModel page)
    {
        if (!page.IsLoaded && !_gaveUp)
        {
            // The document is not ready, which is not the same as a page with no text: ask again soon instead of keeping the page empty.
            _reading = false;
            _retries++;
            if (_retries > MaxRetries)
            {
                _gaveUp = true;
                ReadNext();
                return;
            }

            _loads.Add(Signal.Timer(RetryDelay, RxSchedulers.MainThreadScheduler).SubscribeSafe(_ => ReadNext(), ErrorTrace.Write));
            return;
        }

        _retries = 0;
        var first = _blocks.Count;
        _starts[PagesRead] = first;
        if (_pages.Length > 1 && page.Blocks is [{ } opening, ..])
        {
            _blocks.Add(PageHeading(page, opening));
        }

        _blocks.AddRange(page.Blocks);
        var text = new TextBlock[_blocks.Count];
        _text.CopyTo(text, 0);
        for (var i = first; i < text.Length; i++)
        {
            text[i] = new(_blocks[i].Text, _blocks[i].Level);
        }

        _text = text;
        PagesRead++;
        _reading = false;
        _changes.OnNext(new(first, text.Length));
        _read.OnNext(PagesRead - 1);
        ReadNext();
    }
}
