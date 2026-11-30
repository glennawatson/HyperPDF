// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdf.ViewModels.Finding;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Exercises advanced search on a locally opened PDF.</summary>
public sealed class AdvancedFindTests
{
    /// <summary>The generated file has both a common term and a different marker on each page.</summary>
    private const int PageCount = 3;

    /// <summary>Total hits from the common term and the one extra marker.</summary>
    private const int AnyHits = 4;

    /// <summary>The two terms matched on the qualifying page.</summary>
    private const int AllHits = 2;

    /// <summary>Verifies that all-word search excludes pages carrying only some terms.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Search_AllWords_RequiresEveryTermOnOnePage(CancellationToken token)
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("all-words.pdf", PageCount)]);
        var document = main.SelectedTab!.TryGetDocument()!;
        var query = new FindQuery("quick page1marker", SearchOptions.None, SearchViewModel.AllWords);
        var hits = await new AdvancedFind(document, query, false, false, token).Search(0).ToList().ToTask(token);

        await Assert.That(hits.Select(static page => page.Index)).IsEquivalentTo([0]);
        await Assert.That(hits.SelectMany(static page => page.Text).Count()).IsEqualTo(AllHits);
    }

    /// <summary>Verifies that any-word search includes every matching page with no duplicate occurrences.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Search_AnyWord_DeduplicatesRepeatedTerms(CancellationToken token)
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("any-word.pdf", PageCount)]);
        var document = main.SelectedTab!.TryGetDocument()!;
        var query = new FindQuery("quick quick page1marker", SearchOptions.None, SearchViewModel.AnyWord);
        var hits = await new AdvancedFind(document, query, false, false, token).Search(0).ToList().ToTask(token);

        await Assert.That(hits.Count).IsEqualTo(PageCount);
        await Assert.That(hits.Sum(static page => page.Text.Length)).IsEqualTo(AnyHits);
    }

    /// <summary>Verifies that local notes are returned as navigable landmarks only when requested.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Search_IncludeNotes_ReturnsTheMarkLocation(CancellationToken token)
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("find-note.pdf", PageCount)]);
        var tab = main.SelectedTab!;
        var annotations = tab.Annotations;
        const string words = "remember the deadline";
        using var prompt = annotations.PromptInteraction.RegisterHandler(static context => context.SetOutput(words));
        _ = await annotations.AddNote(0, new(0, 0)).ToTask(token);

        var document = tab.TryGetDocument()!;
        var query = new FindQuery(words, SearchOptions.None, SearchViewModel.Phrase);
        var withNotes = await new AdvancedFind(document, query, false, true, token).Search(0).ToList().ToTask(token);
        var withoutNotes = await new AdvancedFind(document, query, false, false, token).Search(0).ToList().ToTask(token);
        var landmark = withNotes.Single().Landmarks!.Single();

        await Assert.That(landmark.Context).IsEqualTo(words);
        await Assert.That(landmark.Location).IsNotNull();
        await Assert.That(landmark.IsBookmark).IsFalse();
        await Assert.That(withoutNotes).IsEmpty();
    }

    /// <summary>Verifies a bookmark match uses the page destination from the outline.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Search_IncludeBookmarks_ReturnsTheBookmarkDestination(CancellationToken token)
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("find-bookmark.pdf", PageCount)]);
        var document = main.SelectedTab!.TryGetDocument()!;
        var bookmark = document.GetOutline()[0];
        var query = new FindQuery(bookmark.Title, SearchOptions.None, SearchViewModel.Phrase);
        var results = await new AdvancedFind(document, query, true, false, token).Search(0).ToList().ToTask(token);
        var expectedPage = results.Single(page => page.Index == bookmark.Target.PageIndex);

        await Assert.That(expectedPage.Landmarks!.Exists(hit => hit.IsBookmark && string.Equals(hit.Context, bookmark.Title, StringComparison.Ordinal))).IsTrue();
    }
}
