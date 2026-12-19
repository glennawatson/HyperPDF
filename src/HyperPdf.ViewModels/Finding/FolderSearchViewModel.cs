// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using HyperPdf.Core;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Search;
using HyperPdf.Engine;
using HyperPresentation.Core.Reactive;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Finding;

/// <summary>
/// Search every PDF in a folder: results arrive file by file while the search runs off the UI thread, and opening one
/// shows its page with the words found.
/// </summary>
[DebuggerDisplay("FolderSearchViewModel: {Query} in {Folder}: {Results.Count} results")]
public sealed partial class FolderSearchViewModel : ReactiveObject, IDisposable, ILocalisationChildren
{
    /// <summary>The most matches kept per file.</summary>
    private const int MaxMatchesPerFile = 200;

    /// <summary>The services.</summary>
    private readonly AppServices _services;

    /// <summary>Opens a file at a page with the words to show.</summary>
    private readonly Action<string, int, string> _open;

    /// <summary>Owns what ends with the view model: the running search.</summary>
    private readonly MultipleDisposable _lifetime = [];

    /// <summary>Cancels the running search.</summary>
    private CancellationTokenSource? _running;

    /// <summary>Counts the searches started, so a search that finishes late can tell it was replaced.</summary>
    private int _version;

    /// <summary>The resource identity and counts of the displayed search status.</summary>
    private LocalizedMessage _status = LocalizedMessage.Get(UiText, "Choose a folder and the words to find.");

    /// <summary>Initializes a new instance of the <see cref="FolderSearchViewModel"/> class.</summary>
    /// <param name="services">The services.</param>
    /// <param name="open">Opens a file at a page with the words to show.</param>
    public FolderSearchViewModel(AppServices services, Action<string, int, string> open)
    {
        _services = services;
        _open = open;
        _lifetime.Add(Scope.Create(Stop));
    }

    /// <summary>Gets the interaction that asks for a folder.</summary>
    public Interaction<RxVoid, string?> ChooseFolderInteraction { get; } = new();

    /// <summary>Gets the results, in the order the files were searched.</summary>
    public ObservableCollection<FolderSearchResultViewModel> Results { get; } = [];

    /// <summary>Gets or sets the folder searched.</summary>
    [Reactive]
    public partial string Folder { get; set; } = string.Empty;

    /// <summary>Gets or sets the words to find.</summary>
    [Reactive]
    public partial string Query { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether case must match.</summary>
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

    /// <summary>Gets or sets a value indicating whether subfolders are searched too.</summary>
    [Reactive]
    public partial bool IncludeSubfolders { get; set; } = true;

    /// <summary>Gets a value indicating whether a search is running.</summary>
    [Reactive]
    public partial bool IsSearching { get; private set; }

    /// <summary>Gets what the search is doing or found, such as "12 matches in 3 of 40 files".</summary>
    public string Status => _status.Value ?? string.Empty;

    /// <summary>Gets or sets whether to use a valid saved index when one is available.</summary>
    [Reactive]
    public partial bool UseLocalIndex { get; set; } = true;

    /// <summary>Runs a search that ends when every file was searched or the search was stopped.</summary>
    /// <returns>A signal that completes when the search ends.</returns>
    [ReactiveCommand]
    public IObservable<RxVoid> Search()
    {
        Stop();

        // Whatever search was running now belongs to the past, even if no new one starts.
        _version++;
        Results.Clear();
        if (string.IsNullOrWhiteSpace(Query) || !Directory.Exists(Folder))
        {
            SetStatus(LocalizedMessage.Get(UiText, "Choose a folder and the words to find."));
            IsSearching = false;
            return Signal.Return(RxVoid.Default);
        }

        var cancellation = new CancellationTokenSource();
        _running = cancellation;
        return Run(Folder, Query.Trim(), Options(), IncludeSubfolders, new(_version, cancellation.Token));
    }

    /// <summary>Stops the running search; the results so far stay.</summary>
    [ReactiveCommand]
    public void Stop()
    {
        _running?.Cancel();
        _running?.Dispose();
        _running = null;
    }

    /// <summary>Stops the running search and asks the window to close.</summary>
    [ReactiveCommand]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public void Close() => Stop();

    /// <inheritdoc/>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _lifetime.Dispose();

    /// <summary>Counts matches in words: "1 match", "3 matches".</summary>
    /// <param name="count">The count.</param>
    /// <returns>The words.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static LocalizedMessage Matches(int count) =>
        LocalizedMessage.Concat(
            LocalizedMessage.Literal($"{count.ToString(CultureInfo.CurrentCulture)} "),
            LocalizedMessage.Get(UiText, count == 1 ? "match" : "matches"));

    /// <summary>Summarises the matches and the files they are in: "12 matches in 3 files".</summary>
    /// <param name="matches">The matches.</param>
    /// <param name="files">The files with matches.</param>
    /// <returns>The words.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static LocalizedMessage Summary(int matches, int files) =>
        LocalizedMessage.Format(UiText, "{0} in {1} {2}", Matches(matches), files, LocalizedMessage.Get(UiText, files == 1 ? "file" : "files"));

    /// <summary>Searches one PDF's saved page text when the record is still current.</summary>
    /// <param name="index">The index directory.</param>
    /// <param name="path">The original PDF.</param>
    /// <param name="query">The text to find.</param>
    /// <param name="options">The usual matching rules.</param>
    /// <param name="token">Cancels loading and searching.</param>
    /// <returns>The matches, or null when there is no valid record.</returns>
    private static async Task<FolderSearchFile?> SearchIndexedAsync(string index, string path, string query, SearchOptions options, CancellationToken token)
    {
        var pages = await FolderTextIndex.ReadAsync(index, path, token).ConfigureAwait(false);
        return pages is null ? null : HyperPdfIndexedText.Search(path, pages, query, options, MaxMatchesPerFile, token);
    }

    /// <summary>Deletes the derived index and returns an expected failure, if any.</summary>
    /// <param name="folder">The selected source folder.</param>
    /// <returns>Why the index could not be cleared, or null.</returns>
    private static string? ClearIndex(string folder)
    {
        try
        {
            FolderTextIndex.Clear(folder);
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return exception.Message;
        }
    }

    /// <inheritdoc/>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    void ILocalisationChildren.Refresh(HashSet<object> visited)
    {
        this.RaisePropertyChanged(nameof(Status));
        LocalisationRefresh.RefreshCore(_services, visited);
    }

    /// <summary>Searches the files one by one off the UI thread, adding each file's results as it finishes.</summary>
    /// <param name="folder">The folder.</param>
    /// <param name="query">The words.</param>
    /// <param name="options">The options.</param>
    /// <param name="subfolders">Whether to search subfolders.</param>
    /// <param name="run">Stops the search, and says which search it is.</param>
    /// <returns>A signal that completes when the search ends.</returns>
    private IObservable<RxVoid> Run(string folder, string query, SearchOptions options, bool subfolders, FolderSearchRun run)
    {
        var progress = new FolderSearchProgress();
        var index = UseLocalIndex ? FolderTextIndex.DirectoryFor(folder) : null;
        return Signal.Defer(() =>
            {
                IsSearching = true;
                return Signal.Start(() => FolderSearch.FindFiles(folder, subfolders), TaskPoolSequencer.Default).ObserveOn(RxSchedulers.MainThreadScheduler);
            })
            .SwitchMap(files => SearchFiles(files, query, options, run, progress, index))
            .Catch<RxVoid, OperationCanceledException>(_ => Cancelled(run, progress))
            .Finally(() => EndSearch(run));
    }

    /// <summary>Searches the files one after another and adds each file's results as it finishes.</summary>
    /// <param name="files">The files.</param>
    /// <param name="query">The words.</param>
    /// <param name="options">The options.</param>
    /// <param name="run">Stops the search, and says which search it is.</param>
    /// <param name="progress">The counts so far.</param>
    /// <param name="index">The folder's local index directory, or null.</param>
    /// <returns>A signal that completes once the files are done or the search was stopped.</returns>
    private IObservable<RxVoid> SearchFiles(List<string> files, string query, SearchOptions options, FolderSearchRun run, FolderSearchProgress progress, string? index)
    {
        progress.Total = files.Count;
        var token = run.Token;
        return LazySequence.Concat(FileSearches(files, query, options, index, token))
            .TakeUntil(token)
            .ObserveOn(RxSchedulers.MainThreadScheduler)

            // A file that finished just as the search was stopped or replaced must not add old matches to the results.
            .TakeWhile(_ => !token.IsCancellationRequested)
            .Do(found => Record(found, progress))
            .Count()
            .Select(_ => Finish(run, progress));
    }

    /// <summary>Makes the search of each file, one at a time as the caller moves along.</summary>
    /// <param name="files">The files.</param>
    /// <param name="query">The words.</param>
    /// <param name="options">The options.</param>
    /// <param name="index">The folder's local index directory, or null.</param>
    /// <param name="token">Cancels the search.</param>
    /// <returns>A cold signal per file.</returns>
    private IEnumerable<IObservable<FolderSearchFile>> FileSearches(List<string> files, string query, SearchOptions options, string? index, CancellationToken token)
    {
        foreach (var path in files)
        {
            yield return SearchOne(index, path, query, options, token);
        }
    }

    /// <summary>Adds a finished file to the results and the counts, and says how far the search is.</summary>
    /// <param name="found">What was found in the file.</param>
    /// <param name="progress">The counts so far.</param>
    private void Record(FolderSearchFile found, FolderSearchProgress progress)
    {
        Add(found);
        progress.Matches += found.Matches.Length;
        progress.WithMatches += found.Matches.Length > 0 ? 1 : 0;
        progress.Searched++;
        SetStatus(LocalizedMessage.Format(UiText, "{0}; searched {1} of {2}", Summary(progress.Matches, progress.WithMatches), progress.Searched, progress.Total));
    }

    /// <summary>Says how the search ended, unless a newer search owns the status.</summary>
    /// <param name="run">Which search it is.</param>
    /// <param name="progress">The counts.</param>
    /// <returns>The completion value.</returns>
    private RxVoid Finish(FolderSearchRun run, FolderSearchProgress progress)
    {
        if (run.Version == _version)
        {
            var stopped = run.Token.IsCancellationRequested ? LocalizedMessage.Get(UiText, ", stopped") : LocalizedMessage.Literal(string.Empty);
            SetStatus(progress.Total == 0
                ? LocalizedMessage.Get(UiText, "There are no PDF files in this folder.")
                : LocalizedMessage.Format(UiText, "{0} of {1}{2}", Summary(progress.Matches, progress.WithMatches), progress.Total, stopped));
        }

        return RxVoid.Default;
    }

    /// <summary>Handles a search that was stopped part way through a file.</summary>
    /// <param name="run">Which search it is.</param>
    /// <param name="progress">The counts.</param>
    /// <returns>A signal that completes at once.</returns>
    private IObservable<RxVoid> Cancelled(FolderSearchRun run, FolderSearchProgress progress)
    {
        // A newer search replaced this one when its version has moved on, and owns the status.
        if (run.Version == _version)
        {
            SetStatus(LocalizedMessage.Format(UiText, "{0}, stopped", Matches(progress.Matches)));
        }

        return Signal.Return(RxVoid.Default);
    }

    /// <summary>Clears the busy flag, unless a newer search owns it.</summary>
    /// <param name="run">Which search it is.</param>
    private void EndSearch(FolderSearchRun run)
    {
        if (run.Version == _version)
        {
            IsSearching = false;
        }
    }

    /// <summary>Retains a status and notifies its displayed text.</summary>
    /// <param name="message">The resource key and current counts.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void SetStatus(in LocalizedMessage message)
    {
        _status = message;
        this.RaisePropertyChanged(nameof(Status));
    }

    /// <summary>Adds a file's results.</summary>
    /// <param name="found">What was found.</param>
    private void Add(FolderSearchFile found)
    {
        if (found.Problem is { } problem)
        {
            Results.Add(new(found.Path, -1, UiText.Format("Not searched: it {0}.", problem)));
            return;
        }

        foreach (var match in found.Matches)
        {
            Results.Add(new(found.Path, match.PageIndex, match.Snippet));
        }

        if (found.IsTruncated)
        {
            Results.Add(new(found.Path, -1, UiText.Format(UiText.Get("Only the first {0} matches are shown."), MaxMatchesPerFile)));
        }
    }

    /// <summary>Gets the search options.</summary>
    /// <returns>The options.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private SearchOptions Options() => SearchOptionChoices.Of(MatchCase, WholeWord, IgnoreDiacritics, FoldCompatibility);

    /// <summary>Asks for a folder.</summary>
    /// <returns>A signal that ends once a folder is chosen or the choice was given up.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> ChooseFolder() =>
        ChooseFolderInteraction.Handle(RxVoid.Default).ToSignal()
            .Where(static folder => !string.IsNullOrEmpty(folder))
            .Select(folder =>
            {
                Folder = Required.Value(folder);
                return RxVoid.Default;
            });

    /// <summary>Opens a result at its page.</summary>
    /// <param name="result">The result.</param>
    [ReactiveCommand]
    private void Open(FolderSearchResultViewModel? result)
    {
        if (result is { IsMatch: true })
        {
            _open(result.Path, result.PageIndex, Query.Trim());
        }
    }

    /// <summary>Saves a local text index for the chosen folder.</summary>
    /// <returns>A signal ending when indexing stops.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> BuildLocalIndex()
    {
        if (IsSearching || !Directory.Exists(Folder))
        {
            return Signal.Return(RxVoid.Default);
        }

        Stop();
        var folder = Folder;
        var children = IncludeSubfolders;
        var cancellation = new CancellationTokenSource();
        _running = cancellation;
        _version++;
        var run = new FolderSearchRun(_version, cancellation.Token);
        IsSearching = true;
        SetStatus(LocalizedMessage.Get(UiText, "Reading files for the local search index…"));
        return Signal.Start(() => FolderSearch.FindFiles(folder, children), TaskPoolSequencer.Default)
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .SwitchMap(files => BuildEntries(folder, files, run))
            .Catch<RxVoid, IOException>(error => IndexFailed(error.Message))
            .Catch<RxVoid, UnauthorizedAccessException>(error => IndexFailed(error.Message))
            .Finally(() => EndSearch(run));
    }

    /// <summary>Deletes the saved index for the selected folder.</summary>
    /// <returns>A signal ending when the index is cleared.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> ClearLocalIndex()
    {
        if (IsSearching || string.IsNullOrWhiteSpace(Folder))
        {
            return Signal.Return(RxVoid.Default);
        }

        var folder = Folder;
        return Signal.Start(() => ClearIndex(folder), TaskPoolSequencer.Default)
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Select(IndexCleared);
    }

    /// <summary>Runs the selected folder's indexed or direct search.</summary>
    /// <param name="index">The index's directory, or null to search the original files.</param>
    /// <param name="path">The file to search.</param>
    /// <param name="query">The words to find.</param>
    /// <param name="options">The matching rules.</param>
    /// <param name="cancellationToken">Cancels the search.</param>
    /// <returns>The file's matches.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<FolderSearchFile> SearchOne(string? index, string path, string query, SearchOptions options, CancellationToken cancellationToken) => index is null
        ? FolderSearch.Search(_services.Engine, path, query, options, MaxMatchesPerFile)
        : Signal.FromAsync(token => SearchIndexedAsync(index, path, query, options, token), cancellationToken)
            .SubscribeOn(TaskPoolSequencer.Default)
            .SwitchMap(found => found is not null
                ? Signal.Return(found)
                : FolderSearch.Search(_services.Engine, path, query, options, MaxMatchesPerFile));

    /// <summary>Builds the index one file at a time and shows how many entries are ready.</summary>
    /// <param name="folder">The source folder.</param>
    /// <param name="files">The candidate PDFs.</param>
    /// <param name="run">Which search or index job is current.</param>
    /// <returns>A signal ending when the build stops.</returns>
    private IObservable<RxVoid> BuildEntries(string folder, List<string> files, FolderSearchRun run)
    {
        var index = FolderTextIndex.DirectoryFor(folder);
        var progress = new FolderSearchProgress { Total = files.Count };
        return LazySequence.Concat(IndexEntries(index, files, run.Token))
            .TakeUntil(run.Token)
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Do(saved => IndexProgress(saved, progress))
            .Count()
            .Select(_ => IndexBuilt(progress, run))
            .Catch<RxVoid, OperationCanceledException>(_ => Signal.Return(IndexBuilt(progress, run)));
    }

    /// <summary>Creates the individual index operations in file order.</summary>
    /// <param name="index">The index directory.</param>
    /// <param name="files">The source PDFs.</param>
    /// <param name="token">Cancels the index.</param>
    /// <returns>One observable file write at a time.</returns>
    private IEnumerable<IObservable<bool>> IndexEntries(string index, List<string> files, CancellationToken token)
    {
        foreach (var path in files)
        {
            yield return Signal.FromAsync(linked => FolderTextIndex.BuildAsync(_services.Engine, index, path, linked), token).SubscribeOn(TaskPoolSequencer.Default);
        }
    }

    /// <summary>Shows current index progress.</summary>
    /// <param name="saved">Whether this entry is ready.</param>
    /// <param name="progress">The index counts.</param>
    private void IndexProgress(bool saved, FolderSearchProgress progress)
    {
        progress.Searched++;
        progress.WithMatches += saved ? 1 : 0;
        SetStatus(LocalizedMessage.Format(UiText, "Checked {0} of {1} PDFs for the local index.", progress.Searched, progress.Total));
    }

    /// <summary>Reports the completed index, including skipped files.</summary>
    /// <param name="progress">The index counts.</param>
    /// <param name="run">The current index job.</param>
    /// <returns>The completion value.</returns>
    private RxVoid IndexBuilt(FolderSearchProgress progress, FolderSearchRun run)
    {
        if (run.Version == _version)
        {
            SetStatus(LocalizedMessage.Format(
                UiText,
                run.Token.IsCancellationRequested ? "Index stopped. {0} of {1} PDFs are indexed." : "Local index ready for {0} of {1} PDFs.",
                progress.WithMatches,
                progress.Total));
        }

        return RxVoid.Default;
    }

    /// <summary>Reports whether the saved index was cleared.</summary>
    /// <param name="problem">A reason it could not be cleared, or null.</param>
    /// <returns>The completion value.</returns>
    private RxVoid IndexCleared(string? problem)
    {
        SetStatus(problem is null
            ? LocalizedMessage.Get(UiText, "Cleared the saved index for this folder.")
            : LocalizedMessage.Format(UiText, "Could not clear the local index: {0}", problem));
        return RxVoid.Default;
    }

    /// <summary>Reports a failure to build the folder's index.</summary>
    /// <param name="problem">Why indexing stopped.</param>
    /// <returns>A signal that ends at once.</returns>
    private IObservable<RxVoid> IndexFailed(string problem)
    {
        SetStatus(LocalizedMessage.Format(UiText, "Could not build the local index: {0}", problem));
        return Signal.Return(RxVoid.Default);
    }
}
