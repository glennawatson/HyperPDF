// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using BenchmarkDotNet.Attributes;
using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPdf.ViewModels;
using HyperPdf.ViewModels.Finding;
using HyperPdf.ViewModels.Markup;
using HyperPdf.ViewModels.Reading;
using HyperPdf.ViewModels.Tests;
using HyperPdf.ViewModels.Viewing;
using HyperPresentation.Controls.Sheets;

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

    /// <summary>The ink being traced, cleared before each measured stroke.</summary>
    private readonly PageDrawingState _ink = new();

    /// <summary>Room for a page's comments while a click looks for one to pick.</summary>
    private readonly List<PageAnnotation> _pickScratch = [];

    /// <summary>A point on the left edge of the rectangle drawn for the pick and move benchmarks.</summary>
    private readonly SheetPoint _onComment = new(0, Edge + 1, Edge + Edge);

    /// <summary>A drag from the rectangle's edge, part way to a new place.</summary>
    private readonly SheetSpan _moveDrag = new(new(0, Edge + 1, Edge + Edge), new(0, Edge + Edge, Edge + Edge + Edge), false);

    /// <summary>The annotation tools, with the Draw tool chosen.</summary>
    private AnnotationsViewModel _annotations = null!;

    /// <summary>The settings and files created for the run.</summary>
    private TestServices _test = null!;

    /// <summary>The window holding the searched tab.</summary>
    private MainViewModel _main = null!;

    /// <summary>The finished search.</summary>
    private SearchViewModel _search = null!;

    /// <summary>The searched document.</summary>
    private IDocument _document = null!;

    /// <summary>The selection a drag moves.</summary>
    private TextSelection _selection = null!;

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
        _search = _main.SelectedTab!.Search;
        _search.Open();
        _search.Query = SearchWord;
        _ = await TestWait.UntilAsync(() => _search.Results.Count >= Pages && !_search.IsSearching);
        _search.Next();
        _document = _main.SelectedTab!.TryGetDocument()!;
        _annotations = _main.SelectedTab.Annotations;
        _ = _annotations.AddShape(0, AnnotationKind.Rectangle, new(Edge, Edge), new(Edge * (1 + 1 + 1), Edge * (1 + 1 + 1)));
        _ = PageDrawing.Pick(_main.SelectedTab, _onComment, _pickScratch);
        _annotations.Tool = AnnotationTool.Draw;

        // Making the annotation tools starts a scan of the system fonts in the background; finishing it here keeps it out of the measurements.
        _ = _test.Services.FontCatalog;
        _selection = new();
        var first = _search.Results[0].Hit!;
        var next = _search.Results[1].Hit!;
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

    /// <summary>Builds the marks of every match, one of them current.</summary>
    /// <returns>The marks.</returns>
    [Benchmark]
    public SheetMark[] BuildSearchMarks() => PageMarkLists.Build(_search, null);

    /// <summary>Moves a text selection's end between two words, as two steps of a drag do, and marks the selection each time.</summary>
    /// <returns>The marks of the last step.</returns>
    [Benchmark]
    public SheetMark[] DragSelection()
    {
        _ = PageTextChoosing.Follow(_selection, _document, _shortDrag);
        _ = PageMarkLists.Build(null, null, _selection, _document);
        _ = PageTextChoosing.Follow(_selection, _document, _longDrag);
        return PageMarkLists.Build(null, null, _selection, _document);
    }

    /// <summary>Traces two pointer moves of freehand ink, as a drag with the Draw tool does, and marks the points each time.</summary>
    /// <returns>The marks of the last move.</returns>
    [Benchmark]
    public SheetMark[] TraceInk()
    {
        _ink.Clear();
        _ = PageDrawing.Drag(_annotations, _ink, _selection, _document, _shortDrag);
        _ = PageMarkLists.Build(null, null, null, null, _ink);
        _ = PageDrawing.Drag(_annotations, _ink, _selection, _document, _longDrag);
        return PageMarkLists.Build(null, null, null, null, _ink);
    }

    /// <summary>Picks the comment under a click on its outline, as a click with no annotation tool does.</summary>
    /// <returns>Whether a comment was picked.</returns>
    [Benchmark]
    public bool PickComment() => PageDrawing.Pick(_main.SelectedTab!, _onComment, _pickScratch);

    /// <summary>Follows one pointer move of a drag that moves the picked comment, and marks its new place.</summary>
    /// <returns>The marks.</returns>
    [Benchmark]
    public SheetMark[] MoveComment()
    {
        _ = PageDrawing.Move(_annotations, _ink, _moveDrag);
        return PageMarkLists.Build(null, null, null, null, _ink);
    }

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
