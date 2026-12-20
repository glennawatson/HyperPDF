// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Desktop.Views;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels.Sidebar;
using HyperPresentation.Rendering.Cpu;
using Microsoft.Extensions.Logging.Abstractions;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;

namespace HyperPdf.Desktop.Tests;

/// <summary>Draws each panel at the side of a document, and checks the icons over them choose the panel.</summary>
public sealed class SidePanelsTests
{
    /// <summary>The longest wait for the tags' texts.</summary>
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    /// <summary>Verifies that going from one document to another leaves the list shown alone, so nothing in the panel is made twice.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task SwitchingDocuments_LeavesTheListAlone(CancellationToken cancellationToken) =>
        TwoTabs.WithAsync(
            static async (main, _) =>
            {
                using var backend = new CpuRenderBackend(static (_, _, _) => { });
                backend.Resize(new(ViewPictures.Width, ViewPictures.Height));
                var view = new MainView();
                using var bindings = view.Bind(main, NullLogger.Instance);
                List<string> changes = [];
                await ViewPictures.ActAsync(
                    backend,
                    view.Content,
                    async _ =>
                    {
                        using var watches = new MultipleDisposable();
                        foreach (var tab in main.Tabs)
                        {
                            watches.Add(tab.Changed.Where(static change => change.PropertyName!.EndsWith("Mode", StringComparison.Ordinal)).SubscribeSafe(change => changes.Add(change.PropertyName!)));
                        }

                        foreach (var tab in main.Tabs.Concat(main.Tabs).ToArray())
                        {
                            main.SelectedTab = tab;
                            await WindowThread.SettleAsync();
                        }
                    });

                await Assert.That(changes).IsEmpty();
            },
            cancellationToken);

    /// <summary>Verifies a mode shows its panel, and draws it so it can be looked at.</summary>
    /// <param name="mode">The mode.</param>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [MatrixDataSource]
    public Task Panel_IsShownForItsMode([Matrix] SidebarMode mode, CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithMainAsync(
            StructuredTestPdf.CreateTagged(),
            async (main, token) =>
            {
                using var backend = new CpuRenderBackend(static (_, _, _) => { });
                backend.Resize(new(ViewPictures.Width, ViewPictures.Height));
                var tab = main.SelectedTab!;
                tab.SidebarMode = mode;
                tab.SidebarVisible = true;
                var tags = new DocumentTabView();
                using var tagBindings = tags.Bind(tab, NullLogger.Instance);
                if (mode == SidebarMode.Tags)
                {
                    await Assert.That(() => tab.Tags.Items[1].Row.EndsWith("Report", StringComparison.Ordinal)).WaitsFor(static named => named.IsTrue(), Limit, cancellationToken: token);
                }

                var view = new MainView();
                using var bindings = view.Bind(main, NullLogger.Instance);
                List<string> unnamed = [];
                List<string> landmarks = [];
                await ViewPictures.DrawAsync(
                    backend,
                    view.Content,
                    $"panel-{mode}.png",
                    host =>
                    {
                        unnamed = SpokenNames.Missing(host);
                        landmarks = SpokenNames.Landmarks(host);
                    },
                    token);

                await Assert.That(unnamed).IsEmpty();
                await Assert.That(landmarks).IsEquivalentTo(["navigation: Side panel", "main: Pages of the document"]);

                // A panel with nothing in this document gives way to the pages, and its icon is left out.
                var absent = mode is SidebarMode.Layers or SidebarMode.Parts or SidebarMode.Media;
                await Assert.That(tags.SidebarPane.SelectedIndex).IsEqualTo(absent ? (int)SidebarMode.Thumbnails : (int)mode);
                await Assert.That(tags.SidebarPane.Children[(int)mode].IsVisible).IsEqualTo(!absent);
                await Assert.That(tags.Tags.RowCount).IsEqualTo(tab.Tags.Items.Length);
            },
            cancellationToken);
}
