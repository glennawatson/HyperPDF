// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Search;
using HyperPdf.Engine;
using HyperPresentation.Core.Reactive;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Finding;

/// <summary>Builds and uses a persistent local index in the folder search window.</summary>
public sealed partial class FolderSearchViewModel
{
    /// <summary>Gets or sets whether to use a valid saved index when one is available.</summary>
    [Reactive]
    public partial bool UseLocalIndex { get; set; } = true;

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
