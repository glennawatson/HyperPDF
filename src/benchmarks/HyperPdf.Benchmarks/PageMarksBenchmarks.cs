// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using BenchmarkDotNet.Attributes;
using HyperPdf.ViewModels;
using HyperPdf.ViewModels.Finding;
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

    /// <summary>The settings and files created for the run.</summary>
    private TestServices _test = null!;

    /// <summary>The window holding the searched tab.</summary>
    private MainViewModel _main = null!;

    /// <summary>The finished search.</summary>
    private SearchViewModel _search = null!;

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
}
