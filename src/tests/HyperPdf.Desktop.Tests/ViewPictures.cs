// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperCodecs.Images;
using HyperPdf.Core.Theming;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Controls.Icons;
using HyperPresentation.Controls.Shapes;
using HyperPresentation.Controls.Sheets;
using HyperPresentation.Controls.Theming;
using HyperPresentation.Rendering.Cpu;
using HyperPresentation.Text;

namespace HyperPdf.Desktop.Tests;

/// <summary>Draws layouts with the software backend and saves the pictures beside the tests, so a change to a layout can be seen.</summary>
internal static class ViewPictures
{
    /// <summary>The picture's width in pixels.</summary>
    internal const int Width = 1280;

    /// <summary>The picture's height in pixels.</summary>
    internal const int Height = 800;

    /// <summary>The longest wait for the pages on screen to be rendered.</summary>
    private static readonly TimeSpan SettleLimit = TimeSpan.FromSeconds(30);

    /// <summary>The time between checks while waiting.</summary>
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(10);

    /// <summary>Lays out and draws an element tree, then saves the picture.</summary>
    /// <param name="backend">The software backend to draw on.</param>
    /// <param name="root">The tree.</param>
    /// <param name="file">The picture's file name.</param>
    /// <param name="cancellationToken">Ends the save early.</param>
    /// <returns>A task that completes when the picture is saved.</returns>
    internal static Task DrawAsync(CpuRenderBackend backend, IElement root, string file, CancellationToken cancellationToken) =>
        DrawAsync(backend, root, file, static _ => { }, cancellationToken);

    /// <summary>Lays out an element tree, acts on its host, draws it, then saves the picture.</summary>
    /// <param name="backend">The software backend to draw on.</param>
    /// <param name="root">The tree.</param>
    /// <param name="file">The picture's file name.</param>
    /// <param name="act">What to do once the tree is laid out, such as pressing keys.</param>
    /// <param name="cancellationToken">Ends the save early.</param>
    /// <returns>A task that completes when the picture is saved.</returns>
    internal static Task DrawAsync(CpuRenderBackend backend, IElement root, string file, Action<ElementHost> act, CancellationToken cancellationToken) =>
        DrawAsync(
            backend,
            root,
            file,
            host =>
            {
                act(host);
                return Task.CompletedTask;
            },
            cancellationToken);

    /// <summary>Lays out an element tree, acts on its host, saves a picture of it, then checks the window while it is still open.</summary>
    /// <param name="backend">The software backend to draw on.</param>
    /// <param name="root">The tree.</param>
    /// <param name="file">The picture's file name.</param>
    /// <param name="act">What to do once the tree is laid out.</param>
    /// <param name="check">The check.</param>
    /// <param name="cancellationToken">Ends the save early.</param>
    /// <returns>A task that completes when the check is done.</returns>
    internal static Task DrawAsync(CpuRenderBackend backend, IElement root, string file, Action<ElementHost> act, Func<ElementHost, Task> check, CancellationToken cancellationToken) =>
        DrawAsync(
            backend,
            root,
            file,
            host =>
            {
                act(host);
                return Task.CompletedTask;
            },
            check,
            cancellationToken);

    /// <summary>Lays out an element tree, acts on its host and waits for what that starts, draws it, then saves the picture.</summary>
    /// <param name="backend">The software backend to draw on.</param>
    /// <param name="root">The tree.</param>
    /// <param name="file">The picture's file name.</param>
    /// <param name="act">What to do once the tree is laid out.</param>
    /// <param name="cancellationToken">Ends the save early.</param>
    /// <returns>A task that completes when the picture is saved.</returns>
    internal static Task DrawAsync(CpuRenderBackend backend, IElement root, string file, Func<ElementHost, Task> act, CancellationToken cancellationToken) =>
        DrawAsync(backend, root, file, act, static _ => Task.CompletedTask, cancellationToken);

    /// <summary>Lays out an element tree, acts on its host, saves a picture of it, then checks the window while it is still open.</summary>
    /// <param name="backend">The software backend to draw on.</param>
    /// <param name="root">The tree.</param>
    /// <param name="file">The picture's file name.</param>
    /// <param name="act">What to do once the tree is laid out, and to wait for.</param>
    /// <param name="check">The check.</param>
    /// <param name="cancellationToken">Ends the save early.</param>
    /// <returns>A task that completes when the check is done.</returns>
    internal static async Task DrawAsync(CpuRenderBackend backend, IElement root, string file, Func<ElementHost, Task> act, Func<ElementHost, Task> check, CancellationToken cancellationToken)
    {
        using var shapes = new ShapeCache(backend.Surfaces);
        using var text = new FontTextPainter(backend.Surfaces);
        var palette = WindowThemes.ToPalette(ColorSchemes.Dark);
        using var icons = new IconSet(BakeTargets.ForBackend(backend.Kind), shapes);
        using var host = ElementHost.Attach(root, new(palette, ControlMetrics.Default, shapes, text) { Icons = icons });
        host.Resize(new(0, 0, Width, Height));
        _ = ElementLayout.Update(host);
        await act(host);
        _ = ElementLayout.Update(host);
        using (var pass = backend.BeginFrame())
        {
            pass.Clear(palette.Window.Background);
            ElementPainter.Paint(pass, host);
        }

        var image = RedGreenBlueAlphaImage.CopyFromPremultipliedBlueGreenRedAlpha(new(Width, Height), backend.FramePixels, backend.Stride, cancellationToken);
        await ImageFiles.SaveAsync(Path.Combine(AppContext.BaseDirectory, file), image, cancellationToken);
        await check(host);
    }

    /// <summary>Draws a window until the pages it shows have been rendered, so a picture has them.</summary>
    /// <param name="backend">The software backend to draw on.</param>
    /// <param name="host">The window.</param>
    /// <param name="renderer">The renderer of the pages.</param>
    /// <param name="cancellationToken">Ends the wait early.</param>
    /// <returns>A task that completes when nothing on screen is still being rendered.</returns>
    internal static async Task SettleAsync(CpuRenderBackend backend, ElementHost host, SheetRenderer renderer, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(SettleLimit);
        using var timer = new PeriodicTimer(PollInterval);
        bool arrived;
        do
        {
            _ = ElementLayout.Update(host);
            using (var pass = backend.BeginFrame())
            {
                ElementPainter.Paint(pass, host);
            }

            // A render counts as under way until its picture is collected.
            arrived = false;
            while (renderer.Scheduler.HasVisibleWork)
            {
                _ = await timer.WaitForNextTickAsync(limit.Token);
                arrived |= renderer.Collect();
            }
        }
        while (arrived);
    }

    /// <summary>Lays out an element tree and acts on its host, without laying it out or drawing it again, so what the act starts on another thread is not measured half done.</summary>
    /// <param name="backend">The software backend whose surfaces the tree is measured with.</param>
    /// <param name="root">The tree.</param>
    /// <param name="act">What to do once the tree is laid out, such as pressing keys, and to wait for.</param>
    /// <returns>A task that completes when the act is done.</returns>
    internal static async Task ActAsync(CpuRenderBackend backend, IElement root, Func<ElementHost, Task> act)
    {
        using var shapes = new ShapeCache(backend.Surfaces);
        using var text = new FontTextPainter(backend.Surfaces);
        using var icons = new IconSet(BakeTargets.ForBackend(backend.Kind), shapes);
        using var host = ElementHost.Attach(root, new(SoftPalettes.Light, ControlMetrics.Default, shapes, text) { Icons = icons });
        host.Resize(new(0, 0, Width, Height));
        _ = ElementLayout.Update(host);
        await act(host);
    }
}
