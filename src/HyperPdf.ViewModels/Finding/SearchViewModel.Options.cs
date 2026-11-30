// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Finding;

/// <summary>Opt-in search settings and actions that keep results available.</summary>
public sealed partial class SearchViewModel
{
    /// <summary>The default choice, matching the entire phrase.</summary>
    internal const int Phrase = 0;

    /// <summary>The choice that matches one or more terms.</summary>
    internal const int AnyWord = 1;

    /// <summary>The choice requiring all terms in one place.</summary>
    internal const int AllWords = 2;

    /// <summary>Gets the available ways to match the search terms.</summary>
    public static IReadOnlyList<string> MatchChoices { get; } = UiText.CreateChoices(["Exact phrase", "Any word", "All words together"]);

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
}
