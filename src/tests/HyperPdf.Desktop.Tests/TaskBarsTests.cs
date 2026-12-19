// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Desktop.Views;
using HyperPdf.ViewModels;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Rendering.Cpu;
using Microsoft.Extensions.Logging.Abstractions;

namespace HyperPdf.Desktop.Tests;

/// <summary>Checks the window's main tool bar, and that the bar under it is always that of the one task under way.</summary>
public sealed class TaskBarsTests
{
    /// <summary>The pages in the sample document.</summary>
    private const int Pages = 3;

    /// <summary>The longest wait for a command to finish.</summary>
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    /// <summary>The names of the bars that belong to a task.</summary>
    private static readonly string[] TaskBarNames = ["annotateBar", "fillAndSignBar", "editBar", "organiseBar", "measureBar"];

    /// <summary>Verifies starting a task from the tool bar shows its bar, ends the task before it, and pressing it again puts the bar away.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task Tasks_ShowOneBarAtATime(CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithMainAsync(
            static async (main, token) =>
            {
                var view = new MainView();
                using var bindings = view.Bind(main, NullLogger.Instance);
                var before = Shown(view);
                view.Annotate.Click();
                var annotating = Shown(view);
                view.Organise.Click();
                var organising = Shown(view);
                view.FillAndSign.Click();
                var signing = Shown(view);
                var signChecked = view.FillAndSign.IsChecked;
                view.Edit.Click();
                var editing = Shown(view);
                await PressAsync(view.Edit, token);

                await Assert.That(before).IsEmpty();
                await Assert.That(annotating).IsEquivalentTo(["annotateBar"]);
                await Assert.That(organising).IsEquivalentTo(["organiseBar"]);
                await Assert.That(signing).IsEquivalentTo(["fillAndSignBar"]);
                await Assert.That(signChecked).IsTrue();
                await Assert.That(editing).IsEquivalentTo(["editBar"]);
                await Assert.That(Shown(view)).IsEmpty();
            },
            cancellationToken);

    /// <summary>Verifies the page buttons and the page number box move through the document, and the count follows the box.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task PageBox_MovesThroughTheDocument(CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithMainAsync(
            static async (main, _) =>
            {
                var view = new MainView();
                using var bindings = view.Bind(main, NullLogger.Instance);
                var tab = main.SelectedTab!;
                view.NextPage.Click();
                var next = tab.Destination.PageIndex;
                view.Page.Edit("3", 1);
                var used = view.Page.Submit();
                var typed = tab.Destination.PageIndex;
                view.PreviousPage.Click();

                await Assert.That(view.PageCount.Text).IsEqualTo(tab.PageCountText);
                await Assert.That(view.PageCount.Text).Contains("3");
                await Assert.That(used).IsTrue();
                await Assert.That(next).IsEqualTo(1);
                await Assert.That(typed).IsEqualTo(Pages - 1);
                await Assert.That(tab.Destination.PageIndex).IsEqualTo(Pages - 1 - 1);
            },
            cancellationToken);

    /// <summary>Verifies Find shows the find bar with the keyboard in its box, and asking again gives the keyboard back to it.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task Find_ShowsItsBarWithTheKeyboardInIt(CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithMainAsync(
            static async (main, token) =>
            {
                using var backend = new CpuRenderBackend(static (_, _, _) => { });
                backend.Resize(new(ViewPictures.Width, ViewPictures.Height));
                var view = new MainView();
                using var bindings = view.Bind(main, NullLogger.Instance);
                IElement? first = null;
                IElement? again = null;
                await ViewPictures.DrawAsync(
                    backend,
                    view.Content,
                    "main-find.png",
                    async host =>
                    {
                        view.Find.Click();
                        first = host.Focused;
                        host.Focus(null);
                        await PressAsync(view.Find, token);
                        again = host.Focused;
                    },
                    token);

                await Assert.That(first).IsTypeOf<TextField>();
                await Assert.That(again).IsSameReferenceAs(first);
                await Assert.That(main.SelectedTab!.Search.IsOpen).IsTrue();
            },
            cancellationToken);

    /// <summary>Draws the window with each task under way, so the bars can be looked at.</summary>
    /// <param name="task">The task to start.</param>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments("reading")]
    [Arguments("annotate")]
    [Arguments("sign")]
    [Arguments("edit")]
    [Arguments("organise")]
    public Task Window_IsDrawnForEachTask(string task, CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithMainAsync(
            async (main, token) =>
            {
                using var backend = new CpuRenderBackend(static (_, _, _) => { });
                backend.Resize(new(ViewPictures.Width, ViewPictures.Height));
                var view = new MainView();
                using var bindings = view.Bind(main, NullLogger.Instance);
                List<string> unnamed = [];
                await ViewPictures.DrawAsync(
                    backend,
                    view.Content,
                    $"main-{task}.png",
                    async host =>
                    {
                        await StartAsync(backend, host, view, main, task, token);
                        unnamed = SpokenNames.Missing(host);
                    },
                    token);

                await Assert.That(unnamed).IsEmpty();

                await Assert.That(view.Tools.Bounds.Y).IsGreaterThanOrEqualTo(view.Menus.Bounds.Bottom);
                await Assert.That(view.Tabs.Bounds.Y).IsGreaterThanOrEqualTo(view.Tools.Bounds.Bottom);
            },
            cancellationToken);

    /// <summary>Presses a button again: its command takes the next press once it has finished with the last one.</summary>
    /// <param name="button">The button.</param>
    /// <param name="cancellationToken">Ends the wait early.</param>
    /// <returns>A task that completes when the button has been pressed.</returns>
    private static async Task PressAsync(ToolButton button, CancellationToken cancellationToken)
    {
        await WindowThread.SettleAsync();
        await Assert.That(() => button.IsEnabled).WaitsFor(static ready => ready.IsTrue(), Limit, cancellationToken: cancellationToken);
        button.Click();
    }

    /// <summary>Starts a task from the tool bar and waits for the pages to be rendered.</summary>
    /// <param name="backend">The software backend to draw on.</param>
    /// <param name="host">The window.</param>
    /// <param name="view">The window's view.</param>
    /// <param name="main">The window's view model.</param>
    /// <param name="task">The task.</param>
    /// <param name="cancellationToken">Ends the wait early.</param>
    /// <returns>A task that completes when the pages are there.</returns>
    private static Task StartAsync(CpuRenderBackend backend, ElementHost host, MainView view, MainViewModel main, string task, CancellationToken cancellationToken)
    {
        var button = task switch
        {
            "annotate" => view.Annotate,
            "sign" => view.FillAndSign,
            "edit" => view.Edit,
            "organise" => view.Organise,
            _ => null,
        };
        main.SelectedTab!.SidebarVisible = true;
        button?.Click();
        return ViewPictures.SettleAsync(backend, host, main.SelectedTab.Services.RenderHub.Sheets, cancellationToken);
    }

    /// <summary>Gets the names of the task bars in view.</summary>
    /// <param name="view">The window.</param>
    /// <returns>The names.</returns>
    private static string[] Shown(MainView view) =>
        [.. Bars(view.TaskBars).Where(static bar => ElementInput.IsUsable(bar) && TaskBarNames.Contains(bar.Name)).Select(static bar => bar.Name)];

    /// <summary>Gets every tool bar under a panel.</summary>
    /// <param name="panel">The panel.</param>
    /// <returns>The bars.</returns>
    private static IEnumerable<ToolBar> Bars(IPanel panel)
    {
        foreach (var child in panel.Children)
        {
            if (child is ToolBar bar)
            {
                yield return bar;
                continue;
            }

            if (child is not IPanel inner)
            {
                continue;
            }

            foreach (var found in Bars(inner))
            {
                yield return found;
            }
        }
    }
}
