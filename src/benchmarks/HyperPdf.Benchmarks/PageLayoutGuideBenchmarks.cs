// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using BenchmarkDotNet.Attributes;
using HyperPdf.Core.Geometry;
using HyperPdf.ViewModels;
using HyperPdf.ViewModels.Tests;

namespace HyperPdf.Benchmarks;

/// <summary>Measures the alignment step when a page object is dragged.</summary>
public class PageLayoutGuideBenchmarks
{
    /// <summary>The number of pages to split.</summary>
    private const int PageCount = 8;

    /// <summary>Where the moved object starts.</summary>
    private static readonly PageRect GridObject = new(17F, 15F, 20F, 10F);

    /// <summary>How far the object is dragged before snapping.</summary>
    private static readonly PagePoint GridDrag = new(36F, 40F);

    /// <summary>The settings and files created for the run.</summary>
    private TestServices _test = null!;

    /// <summary>The window state that owns the page guides.</summary>
    private MainViewModel _main = null!;

    /// <summary>The local source file reused by the file operations.</summary>
    private string _path = string.Empty;

    /// <summary>Creates the local inputs outside the measurement.</summary>
    /// <returns>A task.</returns>
    [GlobalSetup]
    public async Task Setup()
    {
        _test = new();
        _main = new(_test.Services);
        _path = _test.CreateDocument("source.pdf", PageCount);
        await TestServices.OpenAndWaitAsync(_main, [_path]).ConfigureAwait(false);
    }

    /// <summary>Closes the documents and removes their generated files.</summary>
    [GlobalCleanup]
    public void Cleanup()
    {
        _main.Dispose();
        _test.Dispose();
    }

    /// <summary>Finds where an object snaps on the page grid.</summary>
    /// <returns>The snapped drag distance.</returns>
    [Benchmark]
    public PagePoint SnapToPageGrid() => _main.SelectedTab!.Guides.Snap(GridObject, GridDrag);
}
