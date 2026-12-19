// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.TestAssets;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Tests that Focus Mode keeps the place being read when its text is made again.</summary>
public sealed class FocusModeRestartTests
{
    /// <summary>The pages of the document read.</summary>
    private const int ArticlePages = 3;

    /// <summary>How long a test waits for the text before it gives up and lets the assertion report.</summary>
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);

    /// <summary>How often a test checks whether the text is there.</summary>
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(10);

    /// <summary>Text that changes while a later page is being read comes back at that page, not at the page the viewer was left at.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task TextChange_WhileReadingALaterPage_ComesBackToThatPage(CancellationToken cancellationToken)
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("article.pdf", TestPdf.CreateArticle(ArticlePages))]);
        var tab = main.SelectedTab!;
        tab.FocusMode.IsOn = true;
        await WaitUntilAsync(() => tab.FocusMode.Column.Count > 0, cancellationToken);
        tab.FocusMode.ScrollTo(1, 0);
        await WaitUntilAsync(() => tab.FocusMode.ColumnPage == 1 && tab.FocusMode.TopBlock > 0, cancellationToken);
        var before = tab.FocusMode.TopBlock;

        tab.InvalidateReading();
        await WaitUntilAsync(() => tab.FocusMode.ColumnPage == 1 && tab.FocusMode.TopBlock > 0, cancellationToken);

        await Assert.That(tab.FocusMode.ColumnPage).IsEqualTo(1);
        await Assert.That(tab.FocusMode.TopBlock).IsEqualTo(before);
    }

    /// <summary>Waits until a condition holds, or until the wait limit passes, when the assertion that follows reports it.</summary>
    /// <param name="condition">The condition.</param>
    /// <param name="cancellationToken">Ends the wait early.</param>
    /// <returns>A task that completes when the condition holds or the limit passes.</returns>
    private static async Task WaitUntilAsync(Func<bool> condition, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(WaitLimit);
        using var timer = new PeriodicTimer(PollInterval);
        try
        {
            while (!condition())
            {
                _ = await timer.WaitForNextTickAsync(limit.Token);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // The condition never held; the assertion that follows reports it.
        }
    }
}
