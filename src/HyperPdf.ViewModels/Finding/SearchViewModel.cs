// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Search;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.Primitives.Extensions;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Finding;

/// <summary>Find-in-document state: the query, incremental results and the current hit.</summary>
[DebuggerDisplay("SearchViewModel: {Query}: {Results.Count}")]
public sealed partial class SearchViewModel : ReactiveObject, IDisposable, ILocalisationChildren
{
    /// <summary>The default choice, matching the entire phrase.</summary>
    internal const int Phrase = 0;

    /// <summary>The choice that matches one or more terms.</summary>
    internal const int AnyWord = 1;

    /// <summary>The choice requiring all terms in one place.</summary>
    internal const int AllWords = 2;

    /// <summary>The number of characters of context shown on each side of a hit.</summary>
    private const int ContextLength = 32;

    /// <summary>How long typing must pause before a search starts.</summary>
    private static readonly TimeSpan TypingDelay = TimeSpan.FromMilliseconds(250);

    /// <summary>The owning tab.</summary>
    private readonly DocumentTabViewModel _owner;

    /// <summary>Subscriptions following the query settings.</summary>
    private readonly MultipleDisposable _subscriptions;

    /// <summary>Hits grouped by page, for highlighting.</summary>
    private readonly Dictionary<int, List<SearchHit>> _hitsByPage = [];

    /// <summary>Cancels the running search.</summary>
    private CancellationTokenSource? _search;

    /// <summary>The running search's subscription, which ends the search when disposed.</summary>
    private IDisposable? _run;

    /// <summary>Whether a tab switch stopped a search before it finished.</summary>
    private bool _interrupted;

    /// <summary>Whether the reader stopped the current run.</summary>
    private bool _stopped;

    /// <summary>The document the search results came from.</summary>
    private int _foundDocumentId;

    /// <summary>The page content version used to find the matches.</summary>
    private int _foundContentVersion;

    /// <summary>The page order version used to find the matches.</summary>
    private int _foundStructureVersion;

    /// <summary>Initializes a new instance of the <see cref="SearchViewModel"/> class.</summary>
    /// <param name="owner">The owning tab.</param>
    public SearchViewModel(DocumentTabViewModel owner)
    {
        _owner = owner;
        _subscriptions =
        [

            Signal.Merge(
                this.WhenChanged(static x => x.Query, static x => x.MatchCase, static x => x.WholeWord, static x => x.IgnoreDiacritics, static x => x.FoldCompatibility).AsSignal(),
                this.WhenChanged(static x => x.Match, static x => x.IncludeBookmarks, static x => x.IncludeComments).AsSignal())
                .Throttle(TypingDelay, RxSchedulers.MainThreadScheduler)
                .SubscribeSafe(_ => StartSearch(), ErrorTrace.Write),
            this.WhenChanged(static x => x.SelectedResult)
                .Skip(1)
                .KeepNotNull()

                // The filter reads the current hit: a constructor cannot hand 'this' to a state-passing operator.
                .Where(result => result.Index != CurrentIndex)
                .SubscribeSafe(result => MoveTo(result.Index), ErrorTrace.Write),
            Scope.Create(Cancel)
        ];
    }

    /// <summary>Gets the available ways to match the search terms.</summary>
    public static IReadOnlyList<string> MatchChoices { get; } = UiText.CreateChoices(["Exact phrase", "Any word", "All words together"]);

    /// <summary>Gets a number that changes each time the highlighted hits change, so the pages draw them again.</summary>
    [Reactive]
    public partial int HighlightVersion { get; private set; }

    /// <summary>Gets or sets the query.</summary>
    [Reactive]
    public partial string Query { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether letter case must match.</summary>
    [Reactive]
    public partial bool MatchCase { get; set; }

    /// <summary>Gets or sets a value indicating whether only whole words match.</summary>
    [Reactive]
    public partial bool WholeWord { get; set; }

    /// <summary>Gets or sets a value indicating whether accents are ignored, so "resume" finds "résumé".</summary>
    [Reactive]
    public partial bool IgnoreDiacritics { get; set; }

    /// <summary>Gets or sets a value indicating whether look-alike characters match: curly and straight quotes, dashes and full-width letters.</summary>
    [Reactive]
    public partial bool FoldCompatibility { get; set; }

    /// <summary>Gets or sets a value indicating whether the search bar is open.</summary>
    [Reactive]
    public partial bool IsOpen { get; set; }

    /// <summary>Gets a value indicating whether a search is running.</summary>
    [Reactive]
    public partial bool IsSearching { get; private set; }

    /// <summary>Gets the status text, for example "3 of 12".</summary>
    [Reactive]
    public partial string Status { get; private set; } = string.Empty;

    /// <summary>Gets the index of the current hit, or -1.</summary>
    [Reactive]
    public partial int CurrentIndex { get; private set; } = -1;

    /// <summary>Gets or sets the selected result in the sidebar list.</summary>
    [Reactive]
    public partial SearchResultItemViewModel? SelectedResult { get; set; }

    /// <summary>Gets the results in search order.</summary>
    public ObservableCollection<SearchResultItemViewModel> Results { get; } = [];

    /// <summary>Gets the current hit, if any.</summary>
    public SearchHit? CurrentHit => CurrentIndex >= 0 && CurrentIndex < Results.Count ? Results[CurrentIndex].Hit : null;

    /// <summary>Gets a value indicating whether any page has a search hit to mark.</summary>
    public bool HasHits => _hitsByPage.Count > 0;

    /// <summary>Gets the interaction that shows the options for the current search.</summary>
    public Interaction<SearchViewModel, RxVoid> ShowOptionsInteraction { get; } = new();

    /// <summary>Gets or sets the match choice for this search.</summary>
    [Reactive]
    public partial int Match { get; set; }

    /// <summary>Gets or sets whether bookmark titles can match.</summary>
    [Reactive]
    public partial bool IncludeBookmarks { get; set; }

    /// <summary>Gets or sets whether notes and replies can match.</summary>
    [Reactive]
    public partial bool IncludeComments { get; set; }

    /// <summary>Gets the dialog for choosing page-text matches to mark.</summary>
    public Interaction<RedactionMatchesViewModel, bool> RedactionMatchesInteraction { get; } = new();

    /// <summary>Gets whether the matches still refer to the same page content and order.</summary>
    private bool HaveCurrentMatches => _foundDocumentId == _owner.Source.Id
        && _foundContentVersion == _owner.ContentVersion
        && _foundStructureVersion == (_owner.PagesInUse?.StructureVersion ?? 0);

    /// <summary>Gets the hits on a page.</summary>
    /// <param name="pageIndex">The page.</param>
    /// <returns>The hits, or <see langword="null"/>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public List<SearchHit>? GetHits(int pageIndex) => _hitsByPage.GetValueOrDefault(pageIndex);

    /// <summary>Opens the search bar. The sidebar stays on whichever panel the user chose.</summary>
    public void Open()
    {
        // The bar takes the keyboard when it comes into view, so a bar that is open already is shown again to take it back.
        Hide();
        IsOpen = true;
    }

    /// <summary>Closes the search bar and clears highlights.</summary>
    [ReactiveCommand]
    public void Close()
    {
        Hide();
        Query = string.Empty;
        _interrupted = false;
        Cancel();
        Clear();
    }

    /// <summary>Moves to the next hit.</summary>
    [ReactiveCommand]
    public void Next()
    {
        if (Results.Count > 0)
        {
            MoveTo((CurrentIndex + 1) % Results.Count);
        }
    }

    /// <summary>Moves to the previous hit.</summary>
    [ReactiveCommand]
    public void Previous()
    {
        if (Results.Count > 0)
        {
            MoveTo(CurrentIndex <= 0 ? Results.Count - 1 : CurrentIndex - 1);
        }
    }

    /// <summary>Turns matching of capital and small letters on or off.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void ToggleMatchCase() => MatchCase = !MatchCase;

    /// <summary>Turns matching of whole words only on or off.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void ToggleWholeWord() => WholeWord = !WholeWord;

    /// <summary>Turns ignoring of accents on or off.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void ToggleIgnoreDiacritics() => IgnoreDiacritics = !IgnoreDiacritics;

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose()
    {
        _run?.Dispose();
        _subscriptions.Dispose();
    }

    /// <summary>Restarts the search after the document reloads.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Refresh() => StartSearch();

    /// <summary>Stops page-search I/O and CPU work when its tab loses selection; a search that was not finished starts again when the tab is selected.</summary>
    internal void CancelForTabSwitch()
    {
        _interrupted = _search is not null && IsSearching;
        Cancel();
    }

    /// <summary>Starts again a search the tab switch interrupted, once the document is open.</summary>
    internal void ResumeAfterTabSwitch()
    {
        if (!_interrupted || _owner.TryGetDocument() is null)
        {
            return;
        }

        _interrupted = false;
        StartSearch();
    }

    /// <summary>Gets the text around a hit.</summary>
    /// <param name="document">The document.</param>
    /// <param name="match">The match.</param>
    /// <returns>The context.</returns>
    private static string GetContext(IDocument document, TextMatch match)
    {
        var start = Math.Max(0, match.Start - ContextLength);
        var end = Math.Min(document.GetCharacterCount(match.PageIndex), match.Start + match.Length + ContextLength);
        var text = document.GetText(match.PageIndex, start, end - start);
        return text.ReplaceLineEndings(" ").Trim();
    }

    /// <inheritdoc/>
    void ILocalisationChildren.Refresh(HashSet<object> visited)
    {
        if (Query.Length != 0 || Results.Count != 0 || IsSearching)
        {
            UpdateStatus();
        }

        LocalisationRefresh.RefreshCore(_owner, visited);
    }

    /// <summary>Selects a hit and scrolls to it.</summary>
    /// <param name="index">The hit index.</param>
    private void MoveTo(int index)
    {
        CurrentIndex = index;
        var item = Results[index];
        SelectedResult = item;
        UpdateStatus();
        var bounds = item.Hit?.Bounds;
        _owner.NavigateTo(item.PageIndex, bounds is { Length: > 0 } ? bounds[0] : item.Location, 0);
        HighlightVersion++;
    }

    /// <summary>Takes the search bar out of view.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Hide() => IsOpen = false;

    /// <summary>Cancels the running search.</summary>
    private void Cancel()
    {
        _run?.Dispose();
        _run = null;
        _search?.Cancel();
        _search?.Dispose();
        _search = null;
        IsSearching = false;
    }

    /// <summary>Clears results.</summary>
    private void Clear()
    {
        Results.Clear();
        _hitsByPage.Clear();
        CurrentIndex = -1;
        SelectedResult = null;
        Status = string.Empty;
        HighlightVersion++;
    }

    /// <summary>Starts a new search for the current query.</summary>
    private void StartSearch()
    {
        _interrupted = false;
        _stopped = false;
        Cancel();
        Clear();
        var document = _owner.TryGetDocument();
        if (string.IsNullOrWhiteSpace(Query) || document is null)
        {
            return;
        }

        var options = SearchOptionChoices.Of(MatchCase, WholeWord, IgnoreDiacritics, FoldCompatibility);
        _foundDocumentId = _owner.Source.Id;
        _foundContentVersion = _owner.ContentVersion;
        _foundStructureVersion = _owner.PagesInUse?.StructureVersion ?? 0;
        _search = new();
        _run = RunSearch(document, Query, options, Math.Max(0, _owner.CurrentPageIndex), _search.Token).SubscribeSafe(static _ => { }, ErrorTrace.Write);
    }

    /// <summary>Runs a search, adding results on the UI thread as pages complete.</summary>
    /// <param name="document">The document.</param>
    /// <param name="query">The query.</param>
    /// <param name="options">The options.</param>
    /// <param name="startPage">The page to start from.</param>
    /// <param name="cancellationToken">Cancels the search.</param>
    /// <returns>A cold signal that ends when the search does; unsubscribing stops it.</returns>
    private IObservable<RxVoid> RunSearch(IDocument document, string query, SearchOptions options, int startPage, CancellationToken cancellationToken)
    {
        IsSearching = true;
        Status = UiText.Get("Searching…");

        var pages = Match == Phrase && !IncludeBookmarks && !IncludeComments
            ? DocumentSearch.Search(document, query, options, startPage).Select(static page => new FindPage(page.PageIndex, page.Hits, null))
            : new AdvancedFind(document, new(query, options, Match), IncludeBookmarks, IncludeComments, cancellationToken).Search(startPage);
        return pages
            .TakeUntil(cancellationToken)
            .ObserveOn(RxSchedulers.MainThreadScheduler)

            // A page read before a newer search cancelled this one still arrives; the results now belong to the newer search.
            .Where(_ => !cancellationToken.IsCancellationRequested)
            .Do(page => AddPage(document, page))
            .Count()
            .Select(_ => SearchEnded(cancellationToken));
    }

    /// <summary>Adds the hits of a searched page to the results.</summary>
    /// <param name="document">The document.</param>
    /// <param name="page">The page's hits.</param>
    private void AddPage(IDocument document, FindPage page)
    {
        if (page.Text.Length > 0)
        {
            _hitsByPage.Add(page.Index, [.. page.Text]);
            foreach (var hit in page.Text)
            {
                Results.Add(new(Results.Count, page.Index, hit, GetContext(document, hit.Match)));
            }
        }

        if (page.Landmarks is { } landmarks)
        {
            foreach (var hit in landmarks)
            {
                Results.Add(new(Results.Count, page.Index, null, hit.Context) { Location = hit.Location, IsBookmark = hit.IsBookmark });
            }
        }

        if (CurrentIndex < 0)
        {
            MoveTo(0);
        }

        UpdateStatus();
        HighlightVersion++;
    }

    /// <summary>Shows the search is over, unless a newer search has taken over.</summary>
    /// <param name="cancellationToken">Tells whether this search was cancelled.</param>
    /// <returns>The completion value.</returns>
    private RxVoid SearchEnded(CancellationToken cancellationToken)
    {
        // The last page can finish just as a newer search starts; the busy flag and status now belong to the newer one.
        if (!cancellationToken.IsCancellationRequested)
        {
            IsSearching = false;
            UpdateStatus();
        }

        return RxVoid.Default;
    }

    /// <summary>Updates the status text.</summary>
    private void UpdateStatus() => Status = _stopped
        ? UiText.Format("Stopped · {0} found", Results.Count)
        : Results.Count switch
    {
        0 when IsSearching => UiText.Get("Searching…"),
        0 => UiText.Get("No results"),
        _ => UiText.Format("{0} of {1}{2}", CurrentIndex + 1, Results.Count, (IsSearching ? "+" : string.Empty)),
    };

    /// <summary>Shows search options, keeping the query and results in place.</summary>
    /// <returns>A signal that ends when the options close.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> ShowOptions() => ShowOptionsInteraction.Handle(this).ToSignal();

    /// <summary>Opens the sidebar list of results, with the current result kept selected.</summary>
    /// <returns>Whether to close search options.</returns>
    [ReactiveCommand]
    private bool ShowResults()
    {
        _owner.IsSearchMode = true;
        _owner.SidebarVisible = true;
        return true;
    }

    /// <summary>Stops the search while keeping the results found so far.</summary>
    [ReactiveCommand]
    private void StopSearch()
    {
        if (!IsSearching)
        {
            return;
        }

        _stopped = true;
        Cancel();
        UpdateStatus();
    }

    /// <summary>Saves the results currently shown as a local CSV file.</summary>
    /// <returns>A signal that ends when the file is saved or cancelled.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> SaveResults()
    {
        if (Results.Count == 0 || IsSearching)
        {
            return Signal.Return(RxVoid.Default);
        }

        SearchResultItemViewModel[] snapshot = [.. Results];
        return _owner.SaveLocalReport("-search-results.csv", (stream, token) => LocalReviewReports.WriteSearchAsync(stream, snapshot, token));
    }

    /// <summary>Shows the page-text matches and marks the chosen ones in a single undo group.</summary>
    /// <returns>A signal that ends when the selection closes.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> MarkSearchMatches()
    {
        if (IsSearching || !HasHits)
        {
            _owner.SetNotice(LocalizedMessage.Get(UiText, "Find the text first, then choose the matches to mark for redaction."));
            return Signal.Return(RxVoid.Default);
        }

        if (!HaveCurrentMatches)
        {
            _owner.SetNotice(LocalizedMessage.Get(UiText, "The pages changed. Search again before marking redactions."));
            return Signal.Return(RxVoid.Default);
        }

        var matches = new List<SearchResultItemViewModel>();
        foreach (var result in Results)
        {
            if (result.Hit is { Bounds.Length: > 0 })
            {
                matches.Add(result);
            }
        }

        var selected = new RedactionMatchesViewModel(matches);
        return RedactionMatchesInteraction.Handle(selected).ToSignal().Select(accepted => accepted ? MarkChosenMatches(selected) : RxVoid.Default);
    }

    /// <summary>Marks the chosen rectangles if the PDF is still the one that was searched.</summary>
    /// <param name="selected">The selection confirmed by the reader.</param>
    /// <returns>The completion value.</returns>
    private RxVoid MarkChosenMatches(RedactionMatchesViewModel selected)
    {
        if (!HaveCurrentMatches)
        {
            _owner.SetNotice(LocalizedMessage.Get(UiText, "The pages changed. Search again before marking redactions."));
            return RxVoid.Default;
        }

        if (selected.SelectedCount > 0 && _owner.Annotations.MarkText(AnnotationKind.Redaction, selected.GetBounds(), 0))
        {
            _foundContentVersion = _owner.ContentVersion;
            _owner.SetNotice(LocalizedMessage.Get(UiText, "The chosen text is marked. Use Apply Redactions to remove it from a saved copy."));
        }

        return RxVoid.Default;
    }
}
