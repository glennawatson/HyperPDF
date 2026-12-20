// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Desktop.Views;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Core.Input;
using HyperPresentation.Rendering.Cpu;
using HyperPresentation.Windowing.Windows;
using Microsoft.Extensions.Logging.Abstractions;

namespace HyperPdf.Desktop.Tests;

/// <summary>Sends keys to the bound main window and checks the menu entries they choose.</summary>
public sealed class ShortcutTests
{
    /// <summary>The keys each action has.</summary>
    private const int Keys = 2;

    /// <summary>How long a tab may take to close after its key.</summary>
    private static readonly TimeSpan CloseLimit = TimeSpan.FromSeconds(30);

    /// <summary>How often the test looks whether the tab has closed.</summary>
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(10);

    /// <summary>Verifies that both keys for closing a tab close the tab shown: Control+W is the menu item's shortcut, and Control+F4 is the tab view's own key.</summary>
    /// <param name="key">The key pressed.</param>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(Key.W)]
    [Arguments(Key.F4)]
    public Task CloseTabKeys_CloseTheTabShown(Key key, CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithMainAsync(
            async (main, token) =>
            {
                using var backend = new CpuRenderBackend(static (_, _, _) => { });
                backend.Resize(new(ViewPictures.Width, ViewPictures.Height));
                var view = new MainView();
                using var bindings = view.Bind(main, NullLogger.Instance);

                await ViewPictures.ActAsync(
                    backend,
                    view.Content,
                    host =>
                    {
                        _ = ElementInput.Handle(host, new(WindowEventKind.KeyDown, 0, 0, (uint)key, (uint)KeyModifiers.Control));
                        return Task.CompletedTask;
                    });

                // Closing a tab first runs the form's will-close event, which ends on another thread, so the tab goes a moment after the key.
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
                limit.CancelAfter(CloseLimit);
                using var timer = new PeriodicTimer(PollInterval);
                try
                {
                    while (main.HasTabs)
                    {
                        _ = await timer.WaitForNextTickAsync(limit.Token);
                    }
                }
                catch (OperationCanceledException) when (!token.IsCancellationRequested)
                {
                    // The tab stayed open for the whole limit; the assertion below reports it.
                }

                await Assert.That(main.HasTabs).IsFalse();
            },
            cancellationToken);

    /// <summary>Verifies that every action with two keys is defined with both.</summary>
    /// <param name="action">The action's id.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments("edit.redo")]
    [Arguments("edit.findNext")]
    [Arguments("edit.findPrevious")]
    public async Task Create_GivesEachActionTwoKeys(string action)
    {
        var found = DesktopShortcuts.Create().Snapshot.TryGet(action, out var binding);

        await Assert.That(found).IsTrue();
        await Assert.That(binding!.Chords.Length).IsEqualTo(Keys);
    }
}
