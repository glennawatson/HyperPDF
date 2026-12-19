// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.ViewModels.Reading;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks that Focus Mode's column does not take a page whose document is not ready for a page with no text.</summary>
public sealed class FocusColumnTests
{
    /// <summary>The pages of the test column.</summary>
    private const int Pages = 2;

    /// <summary>How long the column may take to give up on a document that never has text.</summary>
    private static readonly TimeSpan GiveUpLimit = TimeSpan.FromSeconds(20);

    /// <summary>How often the test looks at the column while it waits.</summary>
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(20);

    /// <summary>Verifies that a page asked for while the document is not ready is not counted as read at once.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ReadThrough_DocumentNotReady_DoesNotCountThePageAsRead()
    {
        using var column = new FocusColumn(MakePages());

        column.ReadThrough(0);

        await Assert.That(column.PagesRead).IsEqualTo(0);
        await Assert.That(column.StartOf(0)).IsEqualTo(-1);
    }

    /// <summary>Verifies that a document that never has text is given up on, so the column ends up empty rather than waiting for ever.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ReadThrough_DocumentNeverReady_GivesUpAndEndsEmpty(CancellationToken cancellationToken)
    {
        using var column = new FocusColumn(MakePages());
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(GiveUpLimit);
        using var timer = new PeriodicTimer(PollInterval);

        column.ReadThrough(1);
        while (column.PagesRead < Pages)
        {
            _ = await timer.WaitForNextTickAsync(limit.Token);
        }

        await Assert.That(column.PagesRead).IsEqualTo(Pages);
        await Assert.That(column.Count).IsEqualTo(0);
        await Assert.That(column.GaveUp).IsTrue();
    }

    /// <summary>Makes pages whose document is never ready.</summary>
    /// <returns>The pages.</returns>
    private static FocusPageViewModel[] MakePages()
    {
        var pages = new FocusPageViewModel[Pages];
        for (var i = 0; i < pages.Length; i++)
        {
            pages[i] = new(i, "Page", static () => null);
        }

        return pages;
    }
}
