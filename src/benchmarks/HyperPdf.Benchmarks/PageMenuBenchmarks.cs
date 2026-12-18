// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using BenchmarkDotNet.Attributes;
using HyperPdf.Core.Geometry;
using HyperPdf.ViewModels;
using HyperPdf.ViewModels.Dialogs;
using HyperPdf.ViewModels.Tests;
using HyperPdf.ViewModels.Viewing;

namespace HyperPdf.Benchmarks;

/// <summary>Measures building the right-click menu for a point on a page, as each right click does.</summary>
public class PageMenuBenchmarks
{
    /// <summary>The pages of the document.</summary>
    private const int Pages = 4;

    /// <summary>A point on the first page with no comment or link under it.</summary>
    private static readonly PagePoint OnThePage = new(300, 400);

    /// <summary>The settings and files created for the run.</summary>
    private TestServices _test = null!;

    /// <summary>The window holding the tab.</summary>
    private MainViewModel _main = null!;

    /// <summary>The tab whose pages are right-clicked.</summary>
    private DocumentTabViewModel _tab = null!;

    /// <summary>Opens the document and makes the parts the menu reads, outside the measurement.</summary>
    /// <returns>A task that ends when the document is open.</returns>
    [GlobalSetup]
    public async Task SetupAsync()
    {
        _test = new();
        _main = new(_test.Services);
        await TestServices.OpenAndWaitAsync(_main, [_test.CreateDocument("menu.pdf", Pages)]);
        _tab = _main.SelectedTab!;
        _ = PageMenu();
    }

    /// <summary>Closes the window and removes the generated files.</summary>
    [GlobalCleanup]
    public void Cleanup()
    {
        _main.Dispose();
        _test.Dispose();
    }

    /// <summary>Builds the page's own menu for a point with nothing under it.</summary>
    /// <returns>The entries.</returns>
    [Benchmark]
    public MenuEntry[] PageMenu() => PointMenus.At(_tab, 0, OnThePage, _tab.CopyTextCommand);
}
