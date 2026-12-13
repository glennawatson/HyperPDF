// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperCodecs.Images;
using HyperPdf.Core.Settings;
using HyperPdf.Desktop.Views;
using HyperPdf.Engine;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels;
using HyperPdf.ViewModels.Services;
using HyperPdf.ViewModels.Sidebar;
using HyperPdf.ViewModels.Viewing;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Controls.Shapes;
using HyperPresentation.Controls.Theming;
using HyperPresentation.Rendering.Cpu;
using HyperPresentation.Text;
using Microsoft.Extensions.Logging.Abstractions;

namespace HyperPdf.Desktop.Tests;

/// <summary>Binds the document tab's layout to an open document and draws it without a window.</summary>
public sealed class DocumentTabViewDrawingTests
{
    /// <summary>The pages in the sample document, each with a bookmark.</summary>
    private const int Pages = 3;

    /// <summary>The picture's width in pixels.</summary>
    private const int Width = 1280;

    /// <summary>The picture's height in pixels.</summary>
    private const int Height = 800;

    /// <summary>The longest wait for the document to load.</summary>
    private static readonly TimeSpan LoadLimit = TimeSpan.FromSeconds(30);

    /// <summary>The time between checks while waiting.</summary>
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(10);

    /// <summary>The sidebar lists a document's pages and bookmarks, and its mode buttons switch between the panes.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task that completes when the test ends.</returns>
    [Test]
    public async Task Sidebar_ListsPagesAndBookmarks(CancellationToken cancellationToken)
    {
        var folder = Directory.CreateTempSubdirectory("hyperpdf-tab-view").FullName;
        try
        {
            using var backend = new CpuRenderBackend(static (_, _, _) => { });
            backend.Resize(new(Width, Height));
            using var services = new AppServices(new SettingsStore(Path.Combine(folder, "settings.json")), new HyperPdfEngine(), new FallbackPlatform(), new CpuRenderHead(backend));
            using var main = new MainViewModel(services);
            var path = Path.Combine(folder, "bookmarks.pdf");
            await File.WriteAllBytesAsync(path, TestPdf.Create(Pages), cancellationToken);
            main.Open([path]);
            await Assert.That(main.SelectedTab).IsNotNull();
            var tab = main.SelectedTab!;
            await WaitForAsync(() => tab.IsLoaded && tab.LayoutVersion > 0, cancellationToken);

            var view = new DocumentTabView();
            using var bindings = view.Bind(tab, NullLogger.Instance);
            tab.SidebarVisible = true;
            tab.SidebarMode = SidebarMode.Thumbnails;
            await Assert.That(view.PageList.Items.Count).IsEqualTo(Pages);
            await Assert.That(view.OutlinePane.IsVisible).IsFalse();

            tab.SidebarMode = SidebarMode.Outline;
            await Assert.That(view.OutlinePane.IsVisible).IsTrue();
            await Assert.That(view.PageList.IsVisible).IsFalse();
            await Assert.That(view.Outline.RowCount).IsEqualTo(Pages);

            var window = new MainView();
            using var windowBindings = window.Bind(main, NullLogger.Instance);
            await DrawAsync(backend, window.Content, "document-tab-outline.png", cancellationToken);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>Waits until a condition holds.</summary>
    /// <param name="condition">The condition.</param>
    /// <param name="cancellationToken">Ends the wait early.</param>
    /// <returns>A task that completes when the condition holds.</returns>
    private static async Task WaitForAsync(Func<bool> condition, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(LoadLimit);
        using var timer = new PeriodicTimer(PollInterval);
        while (!condition())
        {
            _ = await timer.WaitForNextTickAsync(limit.Token);
        }
    }

    /// <summary>Lays out and draws an element tree, then saves the picture beside the tests.</summary>
    /// <param name="backend">The software backend to draw on.</param>
    /// <param name="root">The tree.</param>
    /// <param name="file">The picture's file name.</param>
    /// <param name="cancellationToken">Ends the save early.</param>
    /// <returns>A task that completes when the picture is saved.</returns>
    private static async Task DrawAsync(CpuRenderBackend backend, IElement root, string file, CancellationToken cancellationToken)
    {
        using var shapes = new ShapeCache(backend.Surfaces);
        using var text = new FontTextPainter(backend.Surfaces);
        var palette = SoftPalettes.Light;
        using var host = ElementHost.Attach(root, new(palette, ControlMetrics.Default, shapes, text));
        host.Resize(new(0, 0, Width, Height));
        _ = ElementLayout.Update(host);
        using (var pass = backend.BeginFrame())
        {
            pass.Clear(palette.Window.Background);
            ElementPainter.Paint(pass, host);
        }

        var image = RedGreenBlueAlphaImage.CopyFromPremultipliedBlueGreenRedAlpha(new(Width, Height), backend.FramePixels, backend.Stride, cancellationToken);
        await ImageFiles.SaveAsync(Path.Combine(AppContext.BaseDirectory, file), image, cancellationToken);
    }
}
