// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPresentation.Windowing.Windows;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Desktop.Tests;

/// <summary>Checks what the app saves when the system stops it, and what it does when it is started again.</summary>
public sealed class DesktopAppTests
{
    /// <summary>Verifies that the session is saved when the computer sleeps, and again when the session ends.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task SaveWhenTheSystemStops_SavesForSleepAndForTheSessionEnding()
    {
        using var suspending = new Signal<SystemNotice>();
        using var sessionEnding = new Signal<SystemNotice>();
        var saved = 0;
        using var watch = DesktopApp.SaveWhenTheSystemStops(suspending, sessionEnding, () => saved++);

        suspending.OnNext(new(null));
        var afterSleep = saved;
        sessionEnding.OnNext(new(null));

        await Assert.That(afterSleep).IsEqualTo(1);
        await Assert.That(saved).IsEqualTo(1 + 1);
    }

    /// <summary>Verifies that the watch ends when it is disposed.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task SaveWhenTheSystemStops_AfterDispose_SavesNothing()
    {
        using var notices = new Signal<SystemNotice>();
        var saved = 0;
        DesktopApp.SaveWhenTheSystemStops(notices, notices, () => saved++).Dispose();

        notices.OnNext(new(null));

        await Assert.That(saved).IsEqualTo(0);
    }

    /// <summary>Verifies that a later launch's file opens in this window, which comes to the front with the launch's token.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task OpenRequests_OpensTheFilesAndBringsTheWindowForward(CancellationToken cancellationToken) =>
        TwoTabs.WithAsync(
            static async (main, token) =>
            {
                using var window = new StillWindow();
                using var requests = new Signal<LaunchRequest>();
                using var watch = DesktopApp.OpenRequests(requests, main, window);
                var first = main.Tabs[0];

                requests.OnNext(new("a-token", [first.FilePath]));
                await TwoTabs.WaitAsync(() => window.Raised.Count > 0, token);

                await Assert.That(main.SelectedTab).IsSameReferenceAs(first);
                await Assert.That(window.Raised).IsEquivalentTo(["a-token"]);
            },
            cancellationToken);

    /// <summary>Verifies that a failed action is told to the reader in plain words, and one whose document closed says so.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task ShowFailures_TellsTheReaderWhatWentWrong(CancellationToken cancellationToken) =>
        TwoTabs.WithAsync(
            static async (main, token) =>
            {
                const string Failed = "That action did not finish: Broken.";
                const string Closed = "That action stopped because the document was closed or reloaded.";
                using var failures = new Signal<Exception>();
                using var watch = DesktopApp.ShowFailures(failures, main);

                failures.OnNext(new NotSupportedException("Broken."));
                await TwoTabs.WaitAsync(() => main.SelectedTab?.Notice == Failed, token);
                failures.OnNext(new ObjectDisposedException("document"));
                await TwoTabs.WaitAsync(() => main.SelectedTab?.Notice == Closed, token);

                await Assert.That(main.SelectedTab?.Notice).IsEqualTo(Closed);
            },
            cancellationToken);
}
