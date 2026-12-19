// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPresentation.Windowing.Windows;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Desktop.Tests;

/// <summary>Checks what the app saves when the system stops it, and what it does when it is started again.</summary>
public sealed class DesktopAppTests
{
    /// <summary>Verifies that the session is saved when the computer sleeps or the session ends, and not for other notices.</summary>
    /// <param name="kind">The notice.</param>
    /// <param name="saves">How many times the session is saved.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(SystemNoticeKind.Suspending, 1)]
    [Arguments(SystemNoticeKind.SessionEnding, 1)]
    [Arguments(SystemNoticeKind.Resumed, 0)]
    [Arguments(SystemNoticeKind.PreferencesChanged, 0)]
    public async Task SaveWhenTheSystemStops_SavesOnlyWhenTheAppMayStop(SystemNoticeKind kind, int saves)
    {
        using var notices = new Signal<SystemNotice>();
        var saved = 0;
        using var watch = DesktopApp.SaveWhenTheSystemStops(notices, () => saved++);

        notices.OnNext(new(kind, SystemPreferences.Unknown, null));

        await Assert.That(saved).IsEqualTo(saves);
    }

    /// <summary>Verifies that the watch ends when it is disposed.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task SaveWhenTheSystemStops_AfterDispose_SavesNothing()
    {
        using var notices = new Signal<SystemNotice>();
        var saved = 0;
        DesktopApp.SaveWhenTheSystemStops(notices, () => saved++).Dispose();

        notices.OnNext(new(SystemNoticeKind.Suspending, SystemPreferences.Unknown, null));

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
}
