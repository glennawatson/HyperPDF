// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Reading;
using HyperPdf.Core.Settings;
using HyperPdf.ViewModels.Services;
using HyperPresentation.Controls.Blocks;
using HyperPresentation.Text;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.Primitives.Extensions;
using ReactiveUI.Primitives.Signals;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Reading;

/// <summary>
/// Focus Mode for a tab: the document's text in reading order, reflowed into one calm column with the size, spacing,
/// width, colour and typeface the person chooses. Switching between it and the pages keeps the place, Read Aloud is
/// followed and marked, and Read from Here starts reading at a paragraph.
/// </summary>
[DebuggerDisplay("FocusModeViewModel: On={IsOn}")]
public sealed partial class FocusModeViewModel : ReactiveObject, IDisposable, ILocalisationChildren
{
    /// <summary>The smallest text size.</summary>
    private const double MinFontSize = 12;

    /// <summary>The largest text size.</summary>
    private const double MaxFontSize = 32;

    /// <summary>How much Larger and Smaller change the text size.</summary>
    private const double FontStep = 1;

    /// <summary>How far the paragraphs other than the one being read fade.</summary>
    private const double BandDimming = 0.6;

    /// <summary>The index of the serif typeface in <see cref="FontOptions"/>.</summary>
    private const int SerifFont = 1;

    /// <summary>The page colours, in the order of <see cref="PageColourOptions"/>; zero keeps the window's own.</summary>
    private static readonly uint[] Papers = [0, 0xFFF3EBD9, 0xFFDCE7D6, 0xFF1C2431, 0xFFFFFFFF];

    /// <summary>The text colours that go with <see cref="Papers"/>.</summary>
    private static readonly uint[] Inks = [0, 0xFF2B2A28, 0xFF1F2B20, 0xFFD6DCE6, 0xFF1B1B1B];

    /// <summary>The owning tab.</summary>
    private readonly DocumentTabViewModel _owner;

    /// <summary>The application services.</summary>
    private readonly AppServices _services;

    /// <summary>The subscriptions.</summary>
    private readonly MultipleDisposable _subscriptions = [];

    /// <summary>The column and the watch on its pages, replaced when the text may differ.</summary>
    private readonly MultipleDisposable _column = [];

    /// <summary>The page shown at the top of the view.</summary>
    private int _topPage;

    /// <summary>How far down the top page the view is.</summary>
    private double _topFraction;

    /// <summary>The page last marked as being read.</summary>
    private int _markedPage = -1;

    /// <summary>The <see cref="TabReading.TextKey"/> the pages were made for.</summary>
    private long _builtFor = -1;

    /// <summary>The column being filled.</summary>
    private FocusColumn? _filling;

    /// <summary>The page to bring to the top once it is read, or -1.</summary>
    private int _awaited = -1;

    /// <summary>How far down the awaited page the place is.</summary>
    private double _awaitedFraction;

    /// <summary>Initializes a new instance of the <see cref="FocusModeViewModel"/> class.</summary>
    /// <param name="owner">The owning tab.</param>
    /// <param name="services">The application services.</param>
    public FocusModeViewModel(DocumentTabViewModel owner, AppServices services)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(services);
        _owner = owner;
        _services = services;

        // The settings seed the properties before anything listens, so loading them neither saves nor reacts.
        var settings = services.Settings;
        FontSize = settings.FocusFontSize;
        LineSpacing = settings.FocusLineSpacing;
        ParagraphSpacing = settings.FocusParagraphSpacing;
        TextWidth = settings.FocusTextWidth;
        PageColour = (int)settings.FocusPageColour;
        Font = (int)settings.FocusFont;
        FocusBand = settings.FocusBand;
        WordHighlight = settings.ReadAloudHighlight == ReadAloudHighlight.SentenceAndWord;

        // What is read aloud is marked as it moves on, and again when the band is turned on or off.
        _subscriptions.Add(
            Signal.Merge(
                owner.ReadAloud.WhenChanged(static reader => reader.MarksVersion).Skip(1).AsSignal(),
                this.WhenChanged(static x => x.FocusBand).Skip(1).AsSignal(),
                this.WhenChanged(static x => x.WordHighlight).Skip(1).AsSignal()).SubscribeSafe(_ => MarkSpoken(), ErrorTrace.Write));

        // Opening shows the place being viewed; closing returns to the pages at the place read.
        var switches = this.WhenChanged(static x => x.IsOn).Skip(1);
        _subscriptions.Add(switches.Where(static on => on).SubscribeSafe(_ => Open(), ErrorTrace.Write));
        _subscriptions.Add(switches.Where(static on => !on).SubscribeSafe(_ => ReturnToPages(), ErrorTrace.Write));

        // A jump made while Focus Mode is open, such as to a bookmark, a search result or a page, moves the text there.
        _subscriptions.Add(
            owner.WhenChanged(static tab => tab.Destination)
                .Skip(1)
                .Where(_ => IsOn)
                .SubscribeSafe(Follow, ErrorTrace.Write));

        // Text that changes while Focus Mode is open (a reload, recognised text, moved pages) is shown at once.
        _subscriptions.Add(
            Signal.Merge(
                owner.Reading.WhenChanged(static reading => reading.Version).Skip(1),
                owner.WhenChanged(
                    static tab => tab
                    .LayoutVersion).Skip(1)).WithLatestFrom(this.WhenChanged(static x => x.IsOn), static (_, on) => on).Where(static on => on).SubscribeSafe(_ => Reopen(), ErrorTrace.Write));

        // Each setting is saved as it changes; the setters have already kept it in range.
        _subscriptions.Add(
            this.WhenChanged(static x => x.FontSize).Skip(1).SubscribeSafe(size => Save(size, static (saved, value) => saved.FocusFontSize = value), ErrorTrace.Write));
        _subscriptions.Add(
            this.WhenChanged(static x => x.LineSpacing).Skip(1).SubscribeSafe(spacing => Save(spacing, static (saved, value) => saved.FocusLineSpacing = value), ErrorTrace.Write));
        _subscriptions.Add(
            this.WhenChanged(static x => x.ParagraphSpacing).Skip(1).SubscribeSafe(spacing => Save(spacing, static (saved, value) => saved.FocusParagraphSpacing = value), ErrorTrace.Write));
        _subscriptions.Add(
            this.WhenChanged(static x => x.TextWidth).Skip(1).SubscribeSafe(width => Save(width, static (saved, value) => saved.FocusTextWidth = (int)value), ErrorTrace.Write));
        _subscriptions.Add(
            this.WhenChanged(static x => x.PageColour).Skip(1).SubscribeSafe(colour => Save(colour, static (saved, value) => saved.FocusPageColour = (FocusPageColour)value), ErrorTrace.Write));
        _subscriptions.Add(
            this.WhenChanged(static x => x.Font).Skip(1).SubscribeSafe(font => Save(font, static (saved, value) => saved.FocusFont = (FocusFont)value), ErrorTrace.Write));
        _subscriptions.Add(this.WhenChanged(static x => x.FocusBand).Skip(1).SubscribeSafe(on => Save(on, static (saved, value) => saved.FocusBand = value), ErrorTrace.Write));
        _subscriptions.Add(
            this.WhenChanged(static x => x.WordHighlight).Skip(1).SubscribeSafe(
                    on => Save(
                    on,
                    static (saved, value) => saved
                    .ReadAloudHighlight = value ? ReadAloudHighlight.SentenceAndWord : ReadAloudHighlight.Sentence),
                ErrorTrace.Write));
    }

    /// <summary>Gets the page colour choices.</summary>
    public static IReadOnlyList<string> PageColourOptions { get; } = UiText.CreateChoices(["Match the pages", "Soft paper", "Sage", "Calm night", "White"]);

    /// <summary>Gets the typeface choices.</summary>
    public static IReadOnlyList<string> FontOptions { get; } = UiText.CreateChoices(["Sans serif", "Serif"]);

    /// <summary>Gets a signal for each change to what is marked as read aloud: the sentence, the word and whether the text away from them is dimmed.</summary>
    public IObservable<RxVoid> MarksChanged => Signal.Merge(
        _owner.ReadAloud.WhenChanged(static reader => reader.MarksVersion).AsSignal(),
        this.WhenChanged(static x => x.FocusBand).AsSignal(),
        this.WhenChanged(static x => x.WordHighlight).AsSignal());

    /// <summary>Gets the question that shows the window of the text settings, which the window answers when it is closed.</summary>
    public Interaction<FocusModeViewModel, RxVoid> ShowSettingsInteraction { get; } = new();

    /// <summary>Gets or sets a value indicating whether Focus Mode is shown instead of the pages.</summary>
    [Reactive]
    public partial bool IsOn { get; set; }

    /// <summary>Gets the pages, created when Focus Mode first opens.</summary>
    [Reactive]
    public partial FocusPageViewModel[] Pages { get; private set; } = [];

    /// <summary>Gets the place the view was last asked to bring into view; the view scrolls each time it changes.</summary>
    [Reactive]
    public partial FocusScrollRequest ScrollTarget { get; private set; }

    /// <summary>Gets or sets the text size in points; values outside the range are clamped.</summary>
    public double FontSize
    {
        get;
        set => this.RaiseAndSetIfChanged(ref field, Math.Clamp(value, MinFontSize, MaxFontSize));
    }

    /// <summary>Gets or sets the line spacing, as a multiple of the text size.</summary>
    [Reactive]
    public partial double LineSpacing { get; set; }

    /// <summary>Gets or sets the space between paragraphs, as a multiple of the text size.</summary>
    [Reactive]
    public partial double ParagraphSpacing { get; set; }

    /// <summary>Gets or sets the text column width, in characters; fractions are rounded.</summary>
    public double TextWidth
    {
        get;
        set
        {
            _ = this.RaiseAndSetIfChanged(ref field, Math.Round(value));
            this.RaisePropertyChanged(nameof(LineCharacters));
        }
    }

    /// <summary>Gets or sets the page colour's index in <see cref="PageColourOptions"/>; values outside the options are clamped.</summary>
    public int PageColour
    {
        get;
        set
        {
            _ = this.RaiseAndSetIfChanged(ref field, Math.Clamp(value, 0, PageColourOptions.Count - 1));
            this.RaisePropertyChanged(nameof(Paper));
            this.RaisePropertyChanged(nameof(Ink));
        }
    }

    /// <summary>Gets or sets the typeface's index in <see cref="FontOptions"/>; values outside the options are clamped.</summary>
    public int Font
    {
        get;
        set
        {
            _ = this.RaiseAndSetIfChanged(ref field, Math.Clamp(value, 0, FontOptions.Count - 1));
            this.RaisePropertyChanged(nameof(Family));
        }
    }

    /// <summary>Gets or sets a value indicating whether text away from what is being read aloud is dimmed.</summary>
    [Reactive(nameof(Dimming))]
    public partial bool FocusBand { get; set; }

    /// <summary>Gets or sets a value indicating whether the word being read aloud is marked as well as the sentence.</summary>
    [Reactive]
    public partial bool WordHighlight { get; set; }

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

    /// <summary>Records the place at the top of the view, so switching back to the pages keeps it.</summary>
    /// <param name="pageIndex">The page.</param>
    /// <param name="fraction">How far down the page.</param>
    public void ReportTop(int pageIndex, double fraction)
    {
        _topPage = Math.Max(0, pageIndex);
        _topFraction = Math.Clamp(fraction, 0, 1);
    }

    /// <summary>Asks the view to bring a place into view; a newer request replaces one that has not finished.</summary>
    /// <param name="pageIndex">The page.</param>
    /// <param name="fraction">How far down the page, from 0 to 1.</param>
    public void ScrollTo(int pageIndex, double fraction)
    {
        ScrollTarget = ScrollTarget.Next(pageIndex, fraction);
        ReportTop(pageIndex, fraction);
        ShowColumn(pageIndex, fraction);
    }

    /// <summary>Starts reading aloud at a block.</summary>
    /// <param name="block">The block.</param>
    [ReactiveCommand]
    public void ReadFromHere(FocusBlockViewModel block)
    {
        ArgumentNullException.ThrowIfNull(block);
        _owner.ReadAloud.StartAt(block.PageIndex, Math.Max(0, block.FirstCharacter));
    }

    /// <summary>Gets the share of a page's height a box's top is at.</summary>
    /// <param name="pageIndex">The page.</param>
    /// <param name="top">The box's top in points.</param>
    /// <returns>From 0 to 1.</returns>
    public double FractionOf(int pageIndex, float top)
    {
        var sizes = _owner.Source.PageSizes;
        return pageIndex >= 0 && pageIndex < sizes.Length && sizes[pageIndex].Height > 0 ? Math.Clamp(top / sizes[pageIndex].Height, 0, 1) : 0;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _column.Dispose();
        _filling?.Dispose();
        _subscriptions.Dispose();
    }

    /// <inheritdoc/>
    void ILocalisationChildren.Refresh(HashSet<object> visited)
    {
        this.RaisePropertyChanged(nameof(ColumnLabel));
        LocalisationRefresh.RefreshCore(_owner, visited);
        LocalisationRefresh.RefreshCore(_services, visited);
    }

    /// <summary>Creates the pages if needed and brings the place being viewed into view.</summary>
    private void Open()
    {
        var position = _owner.Position;
        Open(position.PageIndex, position.OffsetFraction);
    }

    /// <summary>Creates the pages if needed and brings a place into view.</summary>
    /// <param name="pageIndex">The page.</param>
    /// <param name="fraction">How far down the page, from 0 to 1.</param>
    private void Open(int pageIndex, double fraction)
    {
        // Pages keep what they loaded, so they are made again whenever the text may differ: after a reload, a change of
        // pages or text recognition, as well as when the page count changes.
        var key = _owner.Reading.TextKey;

        // A column that gave up on a document still opening is started again, now that the document has published its layout.
        if (Pages.Length != _owner.PageCount || _builtFor != key || _filling is { GaveUp: true })
        {
            var pages = new FocusPageViewModel[_owner.PageCount];
            for (var i = 0; i < pages.Length; i++)
            {
                pages[i] = new(i, UiText.Format("Page {0}", i + 1), _owner.GetReadingDocument);
            }

            _builtFor = key;
            Pages = pages;
            StartColumn();
        }

        ScrollTo(pageIndex, fraction);
    }

    /// <summary>Moves the text to where a jump through the document went.</summary>
    /// <param name="place">The place jumped to.</param>
    private void Follow(NavigationRequest place)
    {
        if (place.IsRequest)
        {
            ScrollTo(place.PageIndex, place.Target is { } area ? FractionOf(place.PageIndex, area.Top) : place.OffsetFraction);
        }
    }

    /// <summary>Makes the text again after it changed, and brings the place being read back into view, not the place the pages were left at.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Reopen() => Open(_topPage, _topFraction);

    /// <summary>Shows the pages again at the place that was at the top of Focus Mode.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ReturnToPages() => _owner.NavigateTo(_topPage, null, _topFraction);

    /// <summary>Marks what is being read aloud, follows it to a new page and shows the marks in the column.</summary>
    private void MarkSpoken()
    {
        MarkPages();
        MarkColumn();
    }

    /// <summary>Marks what is being read aloud on its page, and follows it to a new page.</summary>
    private void MarkPages()
    {
        var reader = _owner.ReadAloud;
        if (_markedPage >= 0 && _markedPage < Pages.Length && _markedPage != reader.SpokenPage)
        {
            Pages[_markedPage].Mark(TextRange.None, TextRange.None, false);
        }

        _markedPage = reader.SpokenPage;
        if (_markedPage < 0 || _markedPage >= Pages.Length)
        {
            return;
        }

        var page = Pages[_markedPage];
        page.Mark(reader.SpokenRange, reader.SpokenWord, FocusBand);
        FollowSpoken(_markedPage);
    }

    /// <summary>Reads up to the page being read aloud when the column has not reached it; once there, its current paragraph is followed.</summary>
    /// <param name="pageIndex">The page being read aloud.</param>
    private void FollowSpoken(int pageIndex)
    {
        if (!IsOn || !_owner.ReadAloud.IsPlaying || pageIndex == _topPage || _filling?.StartOf(pageIndex) is >= 0)
        {
            return;
        }

        ScrollTo(pageIndex, 0);
    }

    /// <summary>Writes one setting and saves the settings.</summary>
    /// <typeparam name="T">The setting's type.</typeparam>
    /// <param name="value">The value.</param>
    /// <param name="write">Writes the value into the settings.</param>
    private void Save<T>(T value, Action<AppSettings, T> write)
    {
        write(_services.Settings, value);
        _services.SaveSettings();
    }

    /// <summary>Switches Focus Mode on or off.</summary>
    /// <returns>Whether it is now on.</returns>
    [ReactiveCommand]
    private bool Toggle() => IsOn = !IsOn;

    /// <summary>Makes the text larger.</summary>
    /// <returns>The new size.</returns>
    [ReactiveCommand]
    private double Larger() => FontSize = Math.Min(MaxFontSize, FontSize + FontStep);

    /// <summary>Makes the text smaller.</summary>
    /// <returns>The new size.</returns>
    [ReactiveCommand]
    private double Smaller() => FontSize = Math.Max(MinFontSize, FontSize - FontStep);

    /// <summary>Shows the text settings: the size, spacing, width, colour and typeface of the text, and what is marked while reading aloud. They apply as they are changed.</summary>
    /// <returns>A signal that ends when the window is closed.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> ShowSettings() => ShowSettingsInteraction.Handle(this).ToSignal();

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
