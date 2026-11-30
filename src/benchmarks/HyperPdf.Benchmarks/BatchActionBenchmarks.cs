// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using BenchmarkDotNet.Attributes;
using HyperPdf.ViewModels.Output;
using HyperPdf.ViewModels.Tests;

namespace HyperPdf.Benchmarks;

/// <summary>Measures a saved batch action applied to a local PDF.</summary>
public class BatchActionBenchmarks
{
    /// <summary>The number of pages to split.</summary>
    private const int PageCount = 8;

    /// <summary>The settings and files created for the run.</summary>
    private TestServices _test = null!;

    /// <summary>The local source file reused by the file operations.</summary>
    private string _path = string.Empty;

    /// <summary>The output folder used for a single benchmark operation.</summary>
    private string _output = string.Empty;

    /// <summary>Creates the local inputs outside the measurement.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _test = new();
        _path = _test.CreateDocument("source.pdf", PageCount);
        _output = Path.Combine(_test.Directory, "output");
        _ = Directory.CreateDirectory(_output);
    }

    /// <summary>Closes the documents and removes their generated files.</summary>
    [GlobalCleanup]
    public void Cleanup()
    {
        _test.Dispose();
    }

    /// <summary>Cleans document metadata with a saved batch recipe.</summary>
    /// <returns>The processing error, when any.</returns>
    [Benchmark]
    public async Task<string?> ProcessBatchRecipe()
    {
        var result = await BatchActions.ProcessAsync(_test.Services.Engine, _path, _output, new(1, true, false, false, false), CancellationToken.None).ConfigureAwait(false);
        File.Delete(Path.Combine(_output, "source-processed.pdf"));
        return result;
    }
}
