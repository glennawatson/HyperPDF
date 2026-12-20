// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using BenchmarkDotNet.Attributes;

namespace HyperPdf.Benchmarks;

/// <summary>
/// Measures the window the reader sees, with its menu bar, tool bar, side panel and pages: drawing it while nothing changes, starting and
/// ending a task with its bar, moving a page on, and switching between two documents. Each includes the frame that shows the result.
/// </summary>
public class WindowFrameBenchmarks
{
    /// <summary>The documents open.</summary>
    private const int Documents = 2;

    /// <summary>The pages of each document.</summary>
    private const int Pages = 3;

    /// <summary>The window.</summary>
    private BenchmarkWindow _window = null!;

    /// <summary>The document shown.</summary>
    private int _shown;

    /// <summary>Opens the documents and draws both once.</summary>
    /// <returns>A task.</returns>
    [GlobalSetup]
    public async Task SetupAsync()
    {
        _window = new();
        await _window.OpenAsync(Documents, Pages);
    }

    /// <summary>Closes the window.</summary>
    [GlobalCleanup]
    public void Cleanup() => _window.Dispose();

    /// <summary>Draws the window with nothing changed.</summary>
    [Benchmark(Baseline = true)]
    public void DrawStillWindow() => _window.Frame();

    /// <summary>Starts commenting, which shows its bar, and ends it again, with a frame after each.</summary>
    [Benchmark]
    public void StartAndEndCommenting()
    {
        _window.View.Annotate.Click();
        _window.Frame();
        _window.View.Annotate.Click();
        _window.Frame();
    }

    /// <summary>Goes to the next page and back, with a frame after each.</summary>
    [Benchmark]
    public void NextPageAndBack()
    {
        _window.View.NextPage.Click();
        _window.Frame();
        _window.View.PreviousPage.Click();
        _window.Frame();
    }

    /// <summary>Shows the other document.</summary>
    [Benchmark]
    public void SwitchDocument()
    {
        _shown = (_shown + 1) % Documents;
        _window.Main.SelectedTab = _window.Main.Tabs[_shown];
        _window.Frame();
    }
}
