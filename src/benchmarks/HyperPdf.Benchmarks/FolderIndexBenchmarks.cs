// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using BenchmarkDotNet.Attributes;
using HyperPdf.Core.Search;
using HyperPdf.ViewModels.Finding;
using HyperPdf.ViewModels.Tests;
using ReactiveUI.Primitives;

namespace HyperPdf.Benchmarks;

/// <summary>Compares direct folder search with a prepared local index.</summary>
public class FolderIndexBenchmarks
{
    /// <summary>The number of pages to split.</summary>
    private const int PageCount = 8;

    /// <summary>The word used by the search benchmarks.</summary>
    private const string SearchWord = "quick";

    /// <summary>The settings and files created for the run.</summary>
    private TestServices _test = null!;

    /// <summary>The local source file reused by the file operations.</summary>
    private string _path = string.Empty;

    /// <summary>The saved index made before measuring repeated lookups.</summary>
    private string _index = string.Empty;

    /// <summary>Creates the local inputs outside the measurement.</summary>
    /// <returns>A task.</returns>
    [GlobalSetup]
    public async Task Setup()
    {
        _test = new();
        _path = _test.CreateDocument("source.pdf", PageCount);
        _index = Path.Combine(_test.Directory, "index");
        _ = await FolderTextIndex.BuildAsync(_test.Services.Engine, _index, _path, CancellationToken.None).ConfigureAwait(false);
    }

    /// <summary>Closes the documents and removes their generated files.</summary>
    [GlobalCleanup]
    public void Cleanup()
    {
        _test.Dispose();
    }

    /// <summary>Loads and searches a saved local text index.</summary>
    /// <returns>The number of matches.</returns>
    [Benchmark]
    public async Task<int> SearchFolderIndex()
    {
        var pages = await FolderTextIndex.ReadAsync(_index, _path, CancellationToken.None).ConfigureAwait(false);
        return HyperPdf.Engine.HyperPdfIndexedText.Search(_path, pages!, SearchWord, default, PageCount, CancellationToken.None).Matches.Length;
    }

    /// <summary>Searches the same source PDF directly using the usual folder search path.</summary>
    /// <returns>The number of matches.</returns>
    [Benchmark]
    public async Task<int> SearchFolderWithoutIndex()
    {
        var result = await FolderSearch.Search(_test.Services.Engine, _path, SearchWord, default, PageCount).ToTask(CancellationToken.None).ConfigureAwait(false);
        return result.Matches.Length;
    }
}
