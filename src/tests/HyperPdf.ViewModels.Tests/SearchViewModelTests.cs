// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.ViewModels.Finding;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Tests finding text in a document: going between the places found, the options, and marking them for redaction.</summary>
public sealed class SearchViewModelTests
{
    /// <summary>The pages, each holding the word once.</summary>
    private const int Pages = 3;

    /// <summary>Going back from the first place found gives the last, and choosing a result goes to it.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task GoesBetweenThePlacesFound(CancellationToken token)
    {
        using var pages = await FindAsync();
        var search = pages.Tab.Search;

        _ = await search.PreviousCommand.Execute().ToTask(token);
        var last = search.CurrentIndex;
        _ = await search.PreviousCommand.Execute().ToTask(token);
        var before = search.Status;
        search.SelectedResult = search.Results[0];

        await Assert.That(last).IsEqualTo(search.Results.Count - 1);
        await Assert.That(before).IsEqualTo($"{last} of {search.Results.Count}");
        await Assert.That(search.CurrentIndex).IsEqualTo(0);
    }

    /// <summary>Each option is turned on by its button and looks again.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task OptionsLookAgain(CancellationToken token)
    {
        using var pages = await FindAsync();
        var search = pages.Tab.Search;
        var shown = false;
        _ = search.ShowOptionsInteraction.RegisterHandler(context =>
        {
            shown = true;
            context.SetOutput(RxVoid.Default);
        });

        _ = await search.ShowOptionsCommand.Execute().ToTask(token);
        _ = await search.ToggleWholeWordCommand.Execute().ToTask(token);
        _ = await search.ToggleIgnoreDiacriticsCommand.Execute().ToTask(token);
        search.Query = search.Query.ToUpperInvariant();
        _ = await search.ToggleMatchCaseCommand.Execute().ToTask(token);
        _ = await TestWait.UntilAsync(() => search.Status == "No results", () => search.Status);
        _ = await search.PreviousCommand.Execute().ToTask(token);
        var listed = await search.ShowResultsCommand.Execute().ToTask(token);

        await Assert.That(shown).IsTrue();
        await Assert.That(search is { MatchCase: true, WholeWord: true }).IsTrue();
        await Assert.That(listed).IsTrue();
        await Assert.That(pages.Tab is { IsSearchMode: true, SidebarVisible: true }).IsTrue();
    }

    /// <summary>Marking needs places found on pages that have not changed since, and marks only what was chosen.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task MarksOnlyPlacesThatAreStillThere(CancellationToken token)
    {
        using var pages = await OpenPages.TextAsync(Pages);
        var search = pages.Tab.Search;
        var change = false;
        _ = search.RedactionMatchesInteraction.RegisterHandler(context =>
        {
            if (change)
            {
                pages.Tab.ReportPageChange(0);
            }

            context.Input.ChosenRows = [0];
            context.SetOutput(true);
        });

        _ = await search.MarkSearchMatchesCommand.Execute().ToTask(token);
        var early = pages.Tab.Notice;
        await LookAsync(search);
        _ = await search.MarkSearchMatchesCommand.Execute().ToTask(token);
        var marked = pages.Tab.Notice;
        change = true;
        _ = await search.MarkSearchMatchesCommand.Execute().ToTask(token);
        var changedWhileChoosing = pages.Tab.Notice;
        pages.Tab.SetNotice(default);
        _ = await search.MarkSearchMatchesCommand.Execute().ToTask(token);

        await Assert.That(early).IsEqualTo("Find the text first, then choose the matches to mark for redaction.");
        await Assert.That(marked).IsEqualTo("The chosen text is marked. Use Apply Redactions to remove it from a saved copy.");
        await Assert.That(changedWhileChoosing).IsEqualTo("The pages changed. Search again before marking redactions.");
        await Assert.That(pages.Tab.Notice).IsEqualTo(changedWhileChoosing);
    }

    /// <summary>Stopping or saving does nothing when there is no search, and a finished search is not started again by coming back to the tab.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task NothingToStopOrSave(CancellationToken token)
    {
        using var pages = await OpenPages.TextAsync(Pages);
        var search = pages.Tab.Search;

        _ = await search.StopSearchCommand.Execute().ToTask(token);
        _ = await search.SaveResultsCommand.Execute().ToTask(token);
        await LookAsync(search);
        var found = search.Results[0];
        search.CancelForTabSwitch();
        search.ResumeAfterTabSwitch();

        await Assert.That(ReferenceEquals(search.Results[0], found)).IsTrue();
        await Assert.That(search.IsSearching).IsFalse();
    }

    /// <summary>Opens pages and finds the word on each.</summary>
    /// <returns>The open pages.</returns>
    private static async Task<OpenPages> FindAsync()
    {
        var pages = await OpenPages.TextAsync(Pages);
        await LookAsync(pages.Tab.Search);
        return pages;
    }

    /// <summary>Finds the word on each page.</summary>
    /// <param name="search">The search.</param>
    /// <returns>A task.</returns>
    private static async Task LookAsync(SearchViewModel search)
    {
        search.Query = OpenPages.Word;
        _ = await TestWait.UntilAsync(() => search.Results.Count >= Pages && !search.IsSearching, () => search.Status);
    }
}
