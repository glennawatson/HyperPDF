// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Reading;
using HyperPdf.ViewModels.Services;
using HyperPresentation.Controls.Blocks;
using HyperPresentation.Text;
using ReactiveUI;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Reading;

/// <summary>The column of text Focus Mode shows, with what is read aloud marked in it.</summary>
public sealed partial class FocusModeViewModel
{
    /// <summary>How far the paragraphs other than the one being read fade.</summary>
    private const double BandDimming = 0.6;

    /// <summary>The index of the serif typeface in <see cref="FontOptions"/>.</summary>
    private const int SerifFont = 1;

    /// <summary>The page colours, in the order of <see cref="PageColourOptions"/>; zero keeps the window's own.</summary>
    private static readonly uint[] Papers = [0, 0xFFF3EBD9, 0xFFDCE7D6, 0xFF1C2431, 0xFFFFFFFF];

    /// <summary>The text colours that go with <see cref="Papers"/>.</summary>
    private static readonly uint[] Inks = [0, 0xFF2B2A28, 0xFF1F2B20, 0xFFD6DCE6, 0xFF1B1B1B];

    /// <summary>The column and the watch on its pages, replaced when the text may differ.</summary>
    private readonly MultipleDisposable _column = [];

    /// <summary>The column being filled.</summary>
    private FocusColumn? _filling;

    /// <summary>The page to bring to the top once it is read, or -1.</summary>
    private int _awaited = -1;

    /// <summary>How far down the awaited page the place is.</summary>
    private double _awaitedFraction;

    /// <summary>Gets the paragraphs and headings of the document.</summary>
    [Reactive]
    public partial IBlockSource Column { get; private set; } = new ListBlockSource([]);

    /// <summary>Gets the page at the top of the view.</summary>
    [Reactive(nameof(ColumnLabel))]
    public partial int ColumnPage { get; private set; }

    /// <summary>Gets the block at the top of the view.</summary>
    [Reactive]
    public partial int TopBlock { get; private set; }

    /// <summary>Gets the sentence being read aloud, or <see langword="null"/> for none.</summary>
    [Reactive]
    public partial TextHighlight? Sentence { get; private set; }

    /// <summary>Gets the word being read aloud, or <see langword="null"/> for none.</summary>
    [Reactive]
    public partial TextHighlight? Word { get; private set; }

    /// <summary>Gets the paragraph being read aloud, or -1 for none.</summary>
    [Reactive(nameof(Dimming))]
    public partial int CurrentBlock { get; private set; } = -1;

    /// <summary>Gets a value indicating whether the whole document has been read and holds no text.</summary>
    [Reactive]
    public partial bool IsColumnEmpty { get; private set; }

    /// <summary>Gets which page is at the top, of how many.</summary>
    public string ColumnLabel => UiText.Format("Page {0} of {1}", ColumnPage + 1, Math.Max(1, Pages.Length));

    /// <summary>Gets the typeface of the text.</summary>
    public TextFamily Family => Font == SerifFont ? TextFamily.Serif : TextFamily.Sans;

    /// <summary>Gets the colour behind the text, or zero for the window's own.</summary>
    public uint Paper => Papers[PageColour];

    /// <summary>Gets the colour of the text, or zero for the window's own.</summary>
    public uint Ink => Inks[PageColour];

    /// <summary>Gets the longest line, in characters.</summary>
    public int LineCharacters => (int)TextWidth;

    /// <summary>Gets how far the text away from what is being read fades.</summary>
    public double Dimming => FocusBand && CurrentBlock >= 0 ? BandDimming : 0;

    /// <summary>Starts a new column over the pages.</summary>
    private void StartColumn()
    {
        _column.Clear();
        _filling?.Dispose();
        var column = new FocusColumn(Pages);
        _filling = column;
        _awaited = -1;
        TopBlock = 0;
        CurrentBlock = -1;
        Sentence = null;
        Word = null;
        IsColumnEmpty = false;
        _column.Add(column.PageRead.SubscribeSafe(PageArrived, ErrorTrace.Write));
        Column = column;
    }

    /// <summary>Brings a place on a page to the top of the column, reading up to the page first when it is not read yet.</summary>
    /// <param name="pageIndex">The page.</param>
    /// <param name="fraction">How far down the page, from 0 to 1; the paragraph nearest it is shown at the top.</param>
    private void ShowColumn(int pageIndex, double fraction)
    {
        if (_filling is not { } column || Pages.Length == 0)
        {
            return;
        }

        ColumnPage = Math.Clamp(pageIndex, 0, Pages.Length - 1);
        this.RaisePropertyChanged(nameof(ColumnLabel));
        _awaited = ColumnPage;
        _awaitedFraction = fraction;
        column.ReadThrough(ColumnPage);
        ShowAwaited();
    }

    /// <summary>Marks and scrolls to what a newly read page brings.</summary>
    /// <param name="pageIndex">The page read.</param>
    private void PageArrived(int pageIndex)
    {
        IsColumnEmpty = _filling is { Count: 0 } column && column.PagesRead == column.PageCount;
        ShowAwaited();
        if (pageIndex != _owner.ReadAloud.SpokenPage)
        {
            return;
        }

        MarkSpoken();
    }

    /// <summary>Scrolls to the page waited for, once it has been read.</summary>
    private void ShowAwaited()
    {
        if (_awaited < 0 || _filling?.StartOf(_awaited) is not { } start || start < 0)
        {
            return;
        }

        var page = _awaited;
        _awaited = -1;
        TopBlock = NearestBlock(start, page, _awaitedFraction);
    }

    /// <summary>Finds the paragraph of a page whose top is nearest a place on it.</summary>
    /// <param name="start">The page's first paragraph in the column.</param>
    /// <param name="pageIndex">The page.</param>
    /// <param name="fraction">How far down the page, from 0 to 1.</param>
    /// <returns>The paragraph's place in the column.</returns>
    private int NearestBlock(int start, int pageIndex, double fraction)
    {
        // The top of a page is its first paragraph in reading order, even where a second column starts higher.
        if (fraction <= 0 || _filling is not { } column)
        {
            return start;
        }

        var nearest = start;
        var distance = double.MaxValue;
        for (var i = start; column.BlockAt(i) is { } block && block.PageIndex == pageIndex; i++)
        {
            var away = Math.Abs(FractionOf(pageIndex, block.Bounds.Top) - fraction);
            if (away >= distance)
            {
                continue;
            }

            distance = away;
            nearest = i;
        }

        return nearest;
    }

    /// <summary>Works out what the column marks: the sentence and word being read, and the paragraph they are in.</summary>
    private void MarkColumn()
    {
        var page = _owner.ReadAloud.SpokenPage;
        var sentence = FindMark(page, static block => block.Spoken);
        var word = WordHighlight ? FindMark(page, static block => block.Word) : null;
        Sentence = sentence;
        Word = word;
        CurrentBlock = word?.Block ?? sentence?.Block ?? -1;
    }

    /// <summary>Finds the first marked run among a page's paragraphs in the column.</summary>
    /// <param name="pageIndex">The page.</param>
    /// <param name="marked">Gets a paragraph's marked characters.</param>
    /// <returns>The run, or <see langword="null"/> when the page is not read or nothing is marked.</returns>
    private TextHighlight? FindMark(int pageIndex, Func<FocusBlockViewModel, TextRange> marked)
    {
        if (_filling is not { } column || column.StartOf(pageIndex) is not (>= 0 and var start))
        {
            return null;
        }

        for (var i = start; column.BlockAt(i) is { } block && block.PageIndex == pageIndex; i++)
        {
            var range = marked(block);
            if (!range.IsEmpty)
            {
                return new TextHighlight(i, range.Start, range.Length);
            }
        }

        return null;
    }

    /// <summary>Takes note of where the reader has scrolled to, and reads on when the end comes near.</summary>
    /// <param name="index">The block at the top.</param>
    [ReactiveCommand]
    private void ReachBlock(int index)
    {
        if (_filling is not { } column || column.BlockAt(index) is not { } block)
        {
            return;
        }

        TopBlock = index;
        ReportTop(block.PageIndex, FractionOf(block.PageIndex, block.Bounds.Top));
        ColumnPage = block.PageIndex;
        column.ReachedBlock(index);
    }

    /// <summary>Starts reading aloud at a paragraph of the column.</summary>
    /// <param name="index">The paragraph.</param>
    [ReactiveCommand]
    private void ReadBlock(int index)
    {
        if (_filling?.BlockAt(index) is { } block)
        {
            ReadFromHere(block);
        }
    }

    /// <summary>Shows the text of the page before.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void PreviousTextPage() => ScrollTo(Math.Max(0, ColumnPage - 1), 0);

    /// <summary>Shows the text of the page after.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void NextTextPage() => ScrollTo(Math.Min(Math.Max(0, Pages.Length - 1), ColumnPage + 1), 0);
}
