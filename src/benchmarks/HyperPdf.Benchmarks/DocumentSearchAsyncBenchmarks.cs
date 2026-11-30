// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using BenchmarkDotNet.Attributes;
using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Search;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels.Finding;
using HyperPdf.ViewModels.Output;
using ReactiveUI.Primitives;

namespace HyperPdf.Benchmarks;

/// <summary>Measures <c>DocumentSearch.SearchAsync</c> over a 1,000 page document.</summary>
public class DocumentSearchAsyncBenchmarks
{
    /// <summary>The number of pages searched.</summary>
    private const int Pages = 1000;

    /// <summary>A word on exactly one page.</summary>
    private const string RareTerm = "page500marker";

    /// <summary>A word on every page.</summary>
    private const string CommonTerm = "quick";

    /// <summary>The page the search starts from.</summary>
    private const int StartPage = 250;

    /// <summary>The open document and its temporary file.</summary>
    private BenchmarkPdfDocument _document = null!;

    /// <summary>Opens the 1,000 page document.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _document = new(TestPdf.Create(Pages));
        var editor = DocumentFeature<IAnnotationEditor>.Get(_document.Document)!;
        var note = editor.AddNote(0, default, $"{CommonTerm} {RareTerm}", 0);
        _ = editor.AddReply(0, note, $"{CommonTerm} {RareTerm}", ReviewState.Completed);
    }

    /// <summary>Closes the document.</summary>
    [GlobalCleanup]
    public void Cleanup() => _document.Dispose();

    /// <summary>Searches every page for a word found on one page.</summary>
    /// <returns>The number of hits.</returns>
    [Benchmark]
    public Task<int> SearchRareTerm() => CountHitsAsync(RareTerm);

    /// <summary>Searches every page for a word found on every page.</summary>
    /// <returns>The number of hits.</returns>
    [Benchmark]
    public Task<int> SearchCommonTerm() => CountHitsAsync(CommonTerm);

    /// <summary>Searches the same report through the opt-in word matching path.</summary>
    /// <returns>The number of hits.</returns>
    [Benchmark]
    public async Task<int> SearchAdvancedCommonTerm()
    {
        var query = new FindQuery(CommonTerm, SearchOptions.None, SearchViewModel.AnyWord);
        var hits = 0;
        foreach (var page in await new AdvancedFind(_document.Document, query, false, false, CancellationToken.None).Search(StartPage).ToList().ToTask())
        {
            hits += page.Text.Length;
        }

        return hits;
    }

    /// <summary>Stops an ongoing word search after its first result page.</summary>
    /// <returns>The count of retained result pages.</returns>
    [Benchmark]
    public async Task<int> SearchUntilStopped()
    {
        using var stop = new CancellationTokenSource();
        var query = new FindQuery(CommonTerm, SearchOptions.None, SearchViewModel.AnyWord);
        var pages = await new AdvancedFind(_document.Document, query, false, false, stop.Token).Search(StartPage)
            .Do(_ => stop.Cancel()).ToList().ToTask();
        return pages.Count;
    }

    /// <summary>Matches all terms across enabled sources and writes the resulting landmarks to CSV.</summary>
    /// <returns>Whether the report was written.</returns>
    [Benchmark]
    public async Task<bool> SearchSourcesAndSaveCsv()
    {
        var query = new FindQuery($"{CommonTerm} {RareTerm}", SearchOptions.None, SearchViewModel.AllWords);
        var pages = await new AdvancedFind(_document.Document, query, true, true, CancellationToken.None).Search(StartPage).ToList().ToTask();
        var matches = new List<SearchResultItemViewModel>();
        foreach (var page in pages)
        {
            foreach (var hit in page.Text)
            {
                matches.Add(new(matches.Count, page.Index, hit, $"{CommonTerm} {RareTerm}"));
            }

            if (page.Landmarks is not { } landmarks)
            {
                continue;
            }

            foreach (var landmark in landmarks)
            {
                matches.Add(new(matches.Count, page.Index, null, landmark.Context) { IsBookmark = landmark.IsBookmark });
            }
        }

        return await LocalReviewReports.WriteSearchAsync(Stream.Null, [.. matches], CancellationToken.None);
    }

    /// <summary>Searches every page for a word found on every page, as a folder search does, without the rectangles of the hits.</summary>
    /// <returns>The number of hits.</returns>
    [Benchmark]
    public async Task<int> SearchCommonTermWithoutBounds()
    {
        var hits = 0;
        foreach (var result in await DocumentSearch.Search(_document.Document, CommonTerm, SearchOptions.None, StartPage, false).ToList().ToTask())
        {
            hits += result.Hits.Length;
        }

        return hits;
    }

    /// <summary>Counts the hits of a search that starts partway through the document.</summary>
    /// <param name="query">The query.</param>
    /// <returns>The number of hits.</returns>
    private async Task<int> CountHitsAsync(string query)
    {
        var hits = 0;
        foreach (var result in await DocumentSearch.Search(_document.Document, query, SearchOptions.None, StartPage).ToList().ToTask())
        {
            hits += result.Hits.Length;
        }

        return hits;
    }
}
