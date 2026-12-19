// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Desktop.Views;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Controls.Shapes;
using HyperPresentation.Controls.Theming;
using HyperPresentation.Core.Input;
using HyperPresentation.Rendering.Cpu;
using HyperPresentation.Text;
using HyperPresentation.Windowing.Windows;
using Microsoft.Extensions.Logging.Abstractions;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Desktop.Tests;

/// <summary>Binds the main layout and checks the start page, dropped files and the keys of the menus.</summary>
public sealed class MainViewTests
{
    /// <summary>The longest wait for a dropped document.</summary>
    private static readonly TimeSpan OpenLimit = TimeSpan.FromSeconds(30);

    /// <summary>The time between checks while waiting.</summary>
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(10);

    /// <summary>The start page shows only while no document is open.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task StartPage_WithADocumentOpen_IsReplacedByTheTabs(CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithMainAsync(
            static async (main, _) =>
            {
                var view = new MainView();
                using var bindings = view.Bind(main, NullLogger.Instance);
                var startWhileOpen = view.StartPage.IsVisible;
                await main.CloseTabCommand.Execute(main.SelectedTab);

                await Assert.That(startWhileOpen).IsFalse();
                await Assert.That(view.StartPage.IsVisible).IsTrue();
                await Assert.That(view.Documents.IsVisible).IsFalse();
            },
            cancellationToken);

    /// <summary>One recent document can be taken off the list, once one is chosen.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task StartPage_RemovingARecentDocument_ForgetsIt(CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithMainAsync(
            static async (main, _) =>
            {
                var view = new MainView();
                using var bindings = view.Bind(main, NullLogger.Instance);
                main.RecentDocuments.Add(new(main.SelectedTab!.FilePath, DateTimeOffset.UnixEpoch));
                var before = main.RecentDocuments.Count;
                var disabled = !view.RemoveRecent.IsEnabled;
                main.SelectedRecent = main.RecentDocuments[0];
                view.RemoveRecent.Click();

                await Assert.That(before).IsEqualTo(1);
                await Assert.That(disabled).IsTrue();
                await Assert.That(main.RecentDocuments.Count).IsEqualTo(0);
            },
            cancellationToken);

    /// <summary>A file dropped on the window opens.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task DroppedFile_Opens(CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithMainAsync(
            static async (main, token) =>
            {
                var path = main.SelectedTab!.FilePath;
                await main.CloseTabCommand.Execute(main.SelectedTab);
                using var drops = new Signal<DroppedFiles>();
                using var watch = DesktopApp.OpenDrops(drops, main);
                drops.OnNext(new([path], default));
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
                limit.CancelAfter(OpenLimit);
                using var timer = new PeriodicTimer(PollInterval);
                while (main.Tabs.Count == 0)
                {
                    _ = await timer.WaitForNextTickAsync(limit.Token);
                }

                await Assert.That(main.Tabs.Count).IsEqualTo(1);
            },
            cancellationToken);

    /// <summary>The keys that move and nest what is chosen in the side panel reach their menu items.</summary>
    /// <param name="key">The key held with Control and Shift.</param>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(Key.Up)]
    [Arguments(Key.Down)]
    [Arguments(Key.Left)]
    [Arguments(Key.Right)]
    public Task MoveKeys_ChooseTheirMenuItems(Key key, CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithMainAsync(
            async (main, ended) =>
            {
                var view = new MainView();
                using var bindings = view.Bind(main, NullLogger.Instance);
                using var backend = new CpuRenderBackend(static (_, _, _) => { });
                using var shapes = new ShapeCache(backend.Surfaces);
                using var text = new FontTextPainter(backend.Surfaces);
                using var host = ElementHost.Attach(view.Content, new(SoftPalettes.Light, ControlMetrics.Default, shapes, text));
                host.Resize(new(0, 0, ViewPictures.Width, ViewPictures.Height));
                _ = ElementLayout.Update(host);
                var used = ElementMenus.Shortcut(host, key, KeyModifiers.Control | KeyModifiers.Shift);

                await Assert.That(used).IsTrue();
            },
            cancellationToken);
}
