// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using BenchmarkDotNet.Attributes;
using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPdf.ViewModels;
using HyperPdf.ViewModels.Markup;
using HyperPdf.ViewModels.Reading;
using HyperPdf.ViewModels.Tests;
using HyperPdf.ViewModels.Viewing;
using HyperPresentation.Controls.Sheets;
using HyperPresentation.Core.Input;

namespace HyperPdf.Benchmarks;

/// <summary>Measures building the page view's marks from a finished search, as each move to another match does.</summary>
public class PageMarksBenchmarks
{
    /// <summary>The pages searched.</summary>
    private const int Pages = 40;

    /// <summary>A word on every page of the generated document.</summary>
    private const string SearchWord = "quick";

    /// <summary>Where the rectangle drawn for the pick and move benchmarks starts, across and down, in page units.</summary>
    private const float Edge = 100;

    /// <summary>The box the snapshot benchmark saves: 200 page units square, near the first page's top left corner.</summary>
    private static readonly SheetArea SnapshotBox = new(0, 72, 72, 200, 200);

    /// <summary>The buffer each snapshot is encoded into, reused so only the encoding is measured.</summary>
    private readonly ArrayBufferWriter<byte> _picture = new(1 << 20);

    /// <summary>A point on the left edge of the rectangle drawn for the pick and move benchmarks.</summary>
    private readonly SheetPoint _onComment = new(0, Edge + 1, Edge + (Edge / (1 + 1)));

    /// <summary>A drag from the rectangle's edge, part way to a new place.</summary>
    private readonly SheetSpan _moveDrag = new(new(0, Edge + 1, Edge + (Edge / (1 + 1))), new(0, Edge + Edge, Edge + Edge), false);

    /// <summary>The annotation tools, with the Draw tool chosen.</summary>
    private AnnotationsViewModel _annotations = null!;

    /// <summary>The settings and files created for the run.</summary>
    private TestServices _test = null!;

    /// <summary>The window holding the searched tab.</summary>
    private MainViewModel _main = null!;

    /// <summary>The searched tab.</summary>
    private DocumentTabViewModel _tab = null!;

    /// <summary>The searched document.</summary>
    private IDocument _document = null!;

    /// <summary>A drag from the first match to the end of the same word.</summary>
    private SheetSpan _shortDrag;

    /// <summary>A drag from the first match to the next match on the following page.</summary>
    private SheetSpan _longDrag;

    /// <summary>Opens the document and searches it to the end, outside the measurement.</summary>
    /// <returns>A task that ends when the search has finished.</returns>
    [GlobalSetup]
    public async Task SetupAsync()
    {
        _test = new();
        _main = new(_test.Services);
        await TestServices.OpenAndWaitAsync(_main, [_test.CreateDocument("marks.pdf", Pages)]);
        _tab = _main.SelectedTab!;
        _ = _tab.Surface;
        var search = _tab.Search;
        search.Open();
        search.Query = SearchWord;
        _ = await TestWait.UntilAsync(() => search.Results.Count >= Pages && !search.IsSearching);
        search.Next();
        _document = _tab.TryGetDocument()!;
        _tab.IsCaretMode = true;
        _annotations = _tab.Annotations;
        _ = _annotations.AddShape(0, AnnotationKind.Rectangle, new(Edge, Edge), new(Edge * (1 + 1 + 1), Edge * (1 + 1 + 1)));
        PageClicks.Click(_tab, _document, _onComment);

        // Making the annotation tools starts a scan of the system fonts in the background; finishing it here keeps it out of the measurements.
        _ = _test.Services.FontCatalog;
        var first = search.Results[0].Hit!;
        var next = search.Results[1].Hit!;
        var start = MiddleOf(first.Match.PageIndex, first.Bounds[0], false);
        _shortDrag = new(start, MiddleOf(first.Match.PageIndex, first.Bounds[0], true), false);
        _longDrag = new(start, MiddleOf(next.Match.PageIndex, next.Bounds[0], true), false);
    }

    /// <summary>Closes the window and removes the generated files.</summary>
    [GlobalCleanup]
    public void Cleanup()
    {
        _main.Dispose();
        _test.Dispose();
    }

    /// <summary>Puts a page into words for a screen reader, as turning to it does.</summary>
    /// <returns>How many parts the page has.</returns>
    [Benchmark]
    public int ReadPage() => PageReadings.Current(_tab, 0, null)!.Parts.Length;

    /// <summary>Tells a screen reader where the text cursor is on a page it has read already, as each step of the cursor does.</summary>
    /// <returns>The place in the text.</returns>
    [Benchmark]
    public int ReadMovedCursor() => _tab.Surface.Reader.Read(0)!.Caret;

    /// <summary>Makes every mark again, as a move to another match does: the matches, one of them current, and the comments near the page.</summary>
    /// <returns>How many marks there are.</returns>
    [Benchmark]
    public int RemakeMarks()
    {
        _tab.RemakePageMarks();
        return _tab.PageMarks.Count;
    }

    /// <summary>Moves a text selection's end between two words, as two steps of a drag do, and draws the marks again each time.</summary>
    /// <returns>How many marks there are.</returns>
    [Benchmark]
    public int DragSelection()
    {
        _ = PageTextChoosing.Follow(_tab.Selection, _document, _shortDrag);
        _tab.RefreshPageMarks();
        _ = PageTextChoosing.Follow(_tab.Selection, _document, _longDrag);
        _tab.RefreshPageMarks();
        return _tab.PageMarks.Count;
    }

    /// <summary>Traces two pointer moves of freehand ink, as a drag with the Draw tool does, and draws the marks again each time.</summary>
    /// <returns>How many marks there are.</returns>
    [Benchmark]
    public int TraceInk()
    {
        _annotations.Tool = AnnotationTool.Draw;
        _tab.Drawing.Clear();
        _ = PageDrawing.Drag(_annotations, _tab.Drawing, _tab.Selection, _document, _shortDrag);
        _tab.RefreshPageMarks();
        _ = PageDrawing.Drag(_annotations, _tab.Drawing, _tab.Selection, _document, _longDrag);
        _tab.RefreshPageMarks();
        _tab.Drawing.Clear();
        return _tab.PageMarks.Count;
    }

    /// <summary>Follows two pointer moves of a drag that moves the picked comment, and draws its new place each time.</summary>
    /// <returns>How many marks there are.</returns>
    [Benchmark]
    public int MoveComment()
    {
        _ = CommentDrags.Follow(_tab, _document, _moveDrag, true);
        _tab.RefreshPageMarks();
        _ = CommentDrags.Follow(_tab, _document, _moveDrag, false);
        _tab.RefreshPageMarks();
        _tab.Drawing.Box = default;
        _tab.Drawing.Moved = null;
        return _tab.PageMarks.Count;
    }

    /// <summary>Follows the pointer over a word and over a comment's grip, as moves over the pages with no button held do.</summary>
    /// <returns>The last shape of the pointer.</returns>
    [Benchmark]
    public PointerCursor Hover()
    {
        _ = PageHover.Over(_tab, _shortDrag.Start);
        return PageHover.Over(_tab, _onComment);
    }

    /// <summary>Steps the text cursor right and left again, drawing it and keeping it in view.</summary>
    /// <returns>Whether the last key was used.</returns>
    [Benchmark]
    public bool StepCaret()
    {
        _ = PageCaret.Handle(_tab, Key.Right, KeyModifiers.None);
        return PageCaret.Handle(_tab, Key.Left, KeyModifiers.None);
    }

    /// <summary>Offers the pages a key that nothing on them uses, as scrolling with the keys does.</summary>
    /// <returns>Whether it was used.</returns>
    [Benchmark]
    public bool LeaveAKey() => PageKeys.Handle(_tab, Key.PageDown, KeyModifiers.None);

    /// <summary>Renders a box a third of a page wide as a sharp snapshot and encodes it as a PNG, into a reused buffer.</summary>
    /// <returns>How many bytes the picture took.</returns>
    [Benchmark]
    public int Snapshot()
    {
        _picture.ResetWrittenCount();
        _ = PageSnapshots.Encode(_document, SnapshotBox, _picture, CancellationToken.None);
        return _picture.WrittenCount;
    }

    /// <summary>Gets a point just inside one end of a word, half way down it.</summary>
    /// <param name="page">The word's page.</param>
    /// <param name="word">The word's box.</param>
    /// <param name="atEnd">Whether the point is at the word's end rather than its start.</param>
    /// <returns>The point.</returns>
    private static SheetPoint MiddleOf(int page, PageRect word, bool atEnd) =>
        new(page, atEnd ? word.Right - 1 : word.Left + 1, word.Top + (word.Height / (1 + 1)));
}
