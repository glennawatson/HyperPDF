// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Desktop.Views;
using HyperPdf.ViewModels.Finding;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Rendering.Cpu;
using Microsoft.Extensions.Logging.Abstractions;
using ReactiveUI.Primitives;

namespace HyperPdf.Desktop.Tests;

/// <summary>Splits the view of a document, and finds one of several open documents.</summary>
public sealed class DocumentsViewTests
{
    /// <summary>The longest wait for the second view to open its document.</summary>
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    /// <summary>Verifies splitting shows the document's pages twice, each turned on its own, and closing the second view gives its room back.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task Split_ShowsTheDocumentTwice(CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithMainAsync(
            static async (main, token) =>
            {
                using var backend = new CpuRenderBackend(static (_, _, _) => { });
                backend.Resize(new(ViewPictures.Width, ViewPictures.Height));
                var tab = main.SelectedTab!;
                var view = new MainView();
                using var bindings = view.Bind(main, NullLogger.Instance);
                var before = view.SplitPane.IsVisible;
                var page = -1;
                await ViewPictures.DrawAsync(
                    backend,
                    view.Content,
                    "split-view.png",
                    async host =>
                    {
                        ((System.Windows.Input.ICommand)tab.SplitViewCommand).Execute(null);
                        await Assert.That(() => main.SplitTab?.IsLoaded == true).WaitsFor(static opened => opened.IsTrue(), Limit, cancellationToken: token);
                        await ViewPictures.SettleAsync(backend, host, tab.Services.SheetRenderer, token);
                        ((System.Windows.Input.ICommand)main.SplitTab!.NextPageCommand).Execute(null);
                        await ViewPictures.SettleAsync(backend, host, tab.Services.SheetRenderer, token);
                        page = main.SplitTab.CurrentPageIndex;
                    },
                    token);

                await Assert.That(before).IsFalse();
                await Assert.That(view.SplitPane.IsVisible).IsTrue();
                await Assert.That(view.SplitPane.Bounds.Width).IsGreaterThan(0);
                await Assert.That(page).IsEqualTo(1);
                await Assert.That(tab.CurrentPageIndex).IsEqualTo(0);

                ((System.Windows.Input.ICommand)main.SplitTab!.SplitViewCommand).Execute(null);

                await Assert.That(main.SplitTab).IsNull();
                await Assert.That(view.SplitPane.IsVisible).IsFalse();
            },
            cancellationToken);

    /// <summary>Verifies the finder lists the open documents, narrows them to the words typed and goes to the one chosen.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task Finder_GoesToTheDocumentFound(CancellationToken cancellationToken) =>
        TwoTabs.WithAsync(
            static async (main, token) =>
            {
                using var backend = new CpuRenderBackend(static (_, _, _) => { });
                backend.Resize(new(ViewPictures.Width, ViewPictures.Height));
                var view = new MainView();
                using var bindings = view.Bind(main, NullLogger.Instance);
                var shown = main.SelectedTab;
                Dialog? dialog = null;
                await ViewPictures.DrawAsync(
                    backend,
                    view.Content,
                    "tab-finder.png",
                    async host =>
                    {
                        ((System.Windows.Input.ICommand)main.ShowTabFinderCommand).Execute(null);
                        await WindowThread.SettleAsync();
                        dialog = host.Dialog;
                    },
                    token);

                await Assert.That(dialog).IsNotNull();
                await Assert.That(main.SelectedTab).IsSameReferenceAs(shown);
            },
            cancellationToken);

    /// <summary>Verifies typing narrows the list, chooses the first match, and only a chosen document can be gone to.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task Finder_NarrowsAsWordsAreTyped(CancellationToken cancellationToken) =>
        TwoTabs.WithAsync(
            static async (main, _) =>
            {
                using var finder = new TabFinderViewModel(main.Tabs, main.SelectedTab);
                var view = new TabFinderView();
                using var bindings = view.Bind(finder, NullLogger.Instance);
                var all = view.Documents.Items.Count;

                finder.Query = "pages";
                var found = finder.Selected;
                var narrowed = view.Documents.Items.Count;
                finder.Query = "nowhere at all";

                await Assert.That(all).IsEqualTo(main.Tabs.Count);
                await Assert.That(narrowed).IsEqualTo(1);
                await Assert.That(found).IsSameReferenceAs(main.Tabs[0]);
                await Assert.That(finder.Selected).IsNull();
                await Assert.That(view.Documents.Items).IsEmpty();
            },
            cancellationToken);

    /// <summary>Verifies opening a document's row, with Enter or a double click, answers to go to it.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task Finder_GoesToTheRowOpened(CancellationToken cancellationToken) =>
        TwoTabs.WithAsync(
            static async (main, _) =>
            {
                using var finder = new TabFinderViewModel(main.Tabs, main.SelectedTab);
                var view = new TabFinderView();
                using var bindings = view.Bind(finder, NullLogger.Instance);
                var answers = new List<bool>();
                using var answered = finder.Answered.Subscribe(answers.Add);

                view.Documents.Choose(1);
                view.Documents.Activate();
                await WindowThread.SettleAsync();

                await Assert.That(answers).IsEquivalentTo([true]);
                await Assert.That(finder.Selected).IsSameReferenceAs(main.Tabs[1]);
            },
            cancellationToken);
}
