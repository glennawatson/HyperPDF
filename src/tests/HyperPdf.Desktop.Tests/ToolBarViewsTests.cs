// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Measuring;
using HyperPdf.Core.Settings;
using HyperPdf.Desktop.Views;
using HyperPdf.Engine;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels;
using HyperPdf.ViewModels.Services;
using HyperPdf.ViewModels.Viewing;
using HyperPresentation.Rendering.Cpu;
using Microsoft.Extensions.Logging.Abstractions;

namespace HyperPdf.Desktop.Tests;

/// <summary>Binds the bars of a document tab to an open document and checks when they show and what they drive.</summary>
public sealed class ToolBarViewsTests
{
    /// <summary>The pages in the sample document.</summary>
    private const int Pages = 3;

    /// <summary>The longest wait for the document to load.</summary>
    private static readonly TimeSpan LoadLimit = TimeSpan.FromSeconds(30);

    /// <summary>The time between checks while waiting.</summary>
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(10);

    /// <summary>The measure bar follows the tool, keeps one mode on and warns of a scale it cannot read.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task MeasureBar_FollowsTheTool(CancellationToken cancellationToken) =>
        WithTabAsync(
            static async (tab, _) =>
            {
                var view = new MeasureBarView();
                using var bindings = view.Bind(tab.Measure, NullLogger.Instance);
                var before = view.Content.IsVisible;
                tab.Measure.IsOn = true;
                view.Distance.Click();
                var distanceStaysOn = view.Distance.IsChecked;
                view.Area.Click();
                tab.Measure.ScaleText = "nonsense";

                await Assert.That(before).IsFalse();
                await Assert.That(view.Content.IsVisible).IsTrue();
                await Assert.That(distanceStaysOn).IsTrue();
                await Assert.That(tab.Measure.Mode).IsEqualTo(MeasureMode.Area);
                await Assert.That(view.Distance.IsChecked).IsFalse();
                await Assert.That(view.Scale.Error).IsNotEmpty();
                await Assert.That(view.Status.Text).IsNotEmpty();
            },
            cancellationToken);

    /// <summary>The auto scroll, Fill and Sign and signature bars stay out of the way until they apply.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task Bars_ShowOnlyWhenTheyApply(CancellationToken cancellationToken) =>
        WithTabAsync(
            static async (tab, _) =>
            {
                var scroll = new AutoScrollBarView();
                using var scrollBindings = scroll.Bind(tab.PageTools, NullLogger.Instance);
                var sign = new FillAndSignBarView();
                using var signBindings = sign.Bind(tab.FillAndSign, NullLogger.Instance);
                var signatures = new SignatureBarView();
                using var signatureBindings = signatures.Bind(tab.Signatures, NullLogger.Instance);
                var scrollBefore = scroll.Content.IsVisible;
                var signBefore = sign.Content.IsVisible;
                tab.PageTools.IsAutoScrolling = true;

                await Assert.That(scrollBefore).IsFalse();
                await Assert.That(scroll.Content.IsVisible).IsTrue();
                await Assert.That(scroll.Speed.Text).IsNotEmpty();
                await Assert.That(signBefore).IsFalse();
                await Assert.That(sign.StopPlacing.IsVisible).IsFalse();
                await Assert.That(signatures.Content.IsVisible).IsFalse();
            },
            cancellationToken);

    /// <summary>The page navigator moves through the document it is given.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task PageNavigator_GivenADocument_MovesThroughIt(CancellationToken cancellationToken) =>
        WithTabAsync(
            static async (tab, _) =>
            {
                var view = new DocumentTabView();
                using var bindings = view.Bind(tab, NullLogger.Instance);
                view.Navigator.ToLast.Click();
                var last = tab.Destination.PageIndex;
                view.Navigator.Page.Edit("2", 1);
                var typed = tab.PageEntry;

                await Assert.That(last).IsEqualTo(Pages - 1);
                await Assert.That(typed).IsEqualTo("2");
            },
            cancellationToken);

    /// <summary>Opens a sample document and runs a check against its tab.</summary>
    /// <param name="check">The check.</param>
    /// <param name="cancellationToken">Ends the wait early.</param>
    /// <returns>A task that completes when the check is done.</returns>
    internal static Task WithTabAsync(Func<DocumentTabViewModel, CancellationToken, Task> check, CancellationToken cancellationToken) =>
        WithMainAsync((main, token) => check(main.SelectedTab!, token), cancellationToken);

    /// <summary>Opens a sample document and runs a check against the window's view model.</summary>
    /// <param name="check">The check.</param>
    /// <param name="cancellationToken">Ends the wait early.</param>
    /// <returns>A task that completes when the check is done.</returns>
    internal static Task WithMainAsync(Func<MainViewModel, CancellationToken, Task> check, CancellationToken cancellationToken) =>
        WithMainAsync(TestPdf.Create(Pages), check, cancellationToken);

    /// <summary>Opens a document and runs a check against the window's view model.</summary>
    /// <param name="document">The document's bytes.</param>
    /// <param name="check">The check.</param>
    /// <param name="cancellationToken">Ends the wait early.</param>
    /// <returns>A task that completes when the check is done.</returns>
    internal static async Task WithMainAsync(byte[] document, Func<MainViewModel, CancellationToken, Task> check, CancellationToken cancellationToken)
    {
        var folder = Directory.CreateTempSubdirectory("hyperpdf-bars").FullName;
        try
        {
            using var backend = new CpuRenderBackend(static (_, _, _) => { });
            using var services = new AppServices(new SettingsStore(Path.Combine(folder, "settings.json")), new HyperPdfEngine(), new FallbackPlatform(), new CpuRenderHead(backend));
            using var main = new MainViewModel(services);
            var path = Path.Combine(folder, "pages.pdf");
            await File.WriteAllBytesAsync(path, document, cancellationToken);
            main.Open([path]);
            var tab = main.SelectedTab!;
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            limit.CancelAfter(LoadLimit);
            using var timer = new PeriodicTimer(PollInterval);
            while (!tab.IsLoaded || tab.LayoutVersion == 0)
            {
                _ = await timer.WaitForNextTickAsync(limit.Token);
            }

            await check(main, cancellationToken);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
