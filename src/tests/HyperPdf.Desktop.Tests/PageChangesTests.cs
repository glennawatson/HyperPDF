// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Windows.Input;
using HyperPdf.Core.Geometry;
using HyperPdf.Desktop.Views;
using HyperPdf.ViewModels;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Rendering.Cpu;
using Microsoft.Extensions.Logging.Abstractions;

namespace HyperPdf.Desktop.Tests;

/// <summary>Changes pages in a drawn window and checks the pages on screen are drawn again with the change.</summary>
public sealed class PageChangesTests
{
    /// <summary>The first column of the window that only shows pages, past the side panel.</summary>
    private const int PagesLeft = 400;

    /// <summary>The first row of the window that only shows pages, under the bars.</summary>
    private const int PagesTop = 200;

    /// <summary>The bytes of a pixel.</summary>
    private const int PixelBytes = 4;

    /// <summary>The longest wait for a change to show.</summary>
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    /// <summary>The time between drawings while waiting.</summary>
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(10);

    /// <summary>A place on the first page with nothing on it.</summary>
    private static readonly PagePoint Blank = new(300, 400);

    /// <summary>Verifies a comment added to a page shows on the page, and leaves it when undone.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task Comment_ShowsOnThePageAndLeavesIt(CancellationToken cancellationToken) =>
        ChangeAsync(
            "comment",
            static main =>
            {
                var comments = main.SelectedTab!.Annotations;
                _ = comments.AddCaret(0, Blank);
                comments.Deselect();
            },
            static main => Run(main.SelectedTab!.Annotations.UndoCommand),
            cancellationToken);

    /// <summary>Verifies a page turned on its side is drawn that way, and drawn upright when turned back.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task TurnedPage_IsDrawnTurned(CancellationToken cancellationToken) =>
        ChangeAsync(
            "turned",
            static main =>
            {
                main.SelectedTab!.Pages.SelectPages([0]);
                Run(main.SelectedTab.Pages.RotateClockwiseCommand);
            },
            static main => Run(main.SelectedTab!.Pages.UndoCommand),
            cancellationToken);

    /// <summary>Draws the window, changes a page, undoes the change, and checks the pages drawn after each.</summary>
    /// <param name="name">What the change is, which names the picture of it.</param>
    /// <param name="change">Changes a page.</param>
    /// <param name="undo">Undoes it.</param>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    private static Task ChangeAsync(string name, Action<MainViewModel> change, Action<MainViewModel> undo, CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithMainAsync(
            async (main, token) =>
            {
                using var backend = new CpuRenderBackend(static (_, _, _) => { });
                backend.Resize(new(ViewPictures.Width, ViewPictures.Height));
                main.SelectedTab!.SidebarVisible = true;
                var view = new MainView();
                using var bindings = view.Bind(main, NullLogger.Instance);
                byte[] before = [];
                var isChanged = false;
                await ViewPictures.DrawAsync(
                    backend,
                    view.Content,
                    $"page-change-{name}.png",
                    async host =>
                    {
                        before = await PagesAsync(backend, host, main, token);

                        change(main);
                        isChanged = await DrawUntilAsync(backend, host, main, pages => !pages.AsSpan().SequenceEqual(before), token);
                    },
                    async host =>
                    {
                        var changed = await PagesAsync(backend, host, main, token);
                        undo(main);
                        var isBack = await DrawUntilAsync(backend, host, main, pages => !pages.AsSpan().SequenceEqual(changed), token);

                        await Assert.That(isChanged).IsTrue().Because("the page must be drawn again with the change");
                        await Assert.That(isBack).IsTrue().Because("the page must be drawn again once the change is undone");
                    },
                    token);
            },
            cancellationToken);

    /// <summary>Runs a command as a button does.</summary>
    /// <param name="command">The command.</param>
    private static void Run(ICommand command) => command.Execute(null);

    /// <summary>Draws the window again and again until its pages look as they should; an edit is made on another thread.</summary>
    /// <param name="backend">The software backend to draw on.</param>
    /// <param name="host">The window.</param>
    /// <param name="main">The window's view model.</param>
    /// <param name="isDone">Whether the pixels are as they should be.</param>
    /// <param name="cancellationToken">Ends the wait early.</param>
    /// <returns><see langword="true"/> once they are, or <see langword="false"/> when the wait is over.</returns>
    private static async Task<bool> DrawUntilAsync(CpuRenderBackend backend, ElementHost host, MainViewModel main, Func<byte[], bool> isDone, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(Limit);
        using var timer = new PeriodicTimer(PollInterval);
        while (!isDone(await PagesAsync(backend, host, main, cancellationToken)))
        {
            if (limit.IsCancellationRequested)
            {
                return false;
            }

            _ = await timer.WaitForNextTickAsync(cancellationToken);
        }

        return true;
    }

    /// <summary>Draws the window until its pages are rendered and takes the part of it that shows them.</summary>
    /// <param name="backend">The software backend to draw on.</param>
    /// <param name="host">The window.</param>
    /// <param name="main">The window's view model.</param>
    /// <param name="cancellationToken">Ends the wait early.</param>
    /// <returns>The pixels.</returns>
    private static async Task<byte[]> PagesAsync(CpuRenderBackend backend, ElementHost host, MainViewModel main, CancellationToken cancellationToken)
    {
        await ViewPictures.SettleAsync(backend, host, main.SelectedTab!.SheetRenderer, cancellationToken);
        const int rowBytes = (ViewPictures.Width - PagesLeft) * PixelBytes;
        var pixels = new byte[rowBytes * (ViewPictures.Height - PagesTop)];
        for (var row = PagesTop; row < ViewPictures.Height; row++)
        {
            backend.FramePixels.Slice((row * backend.Stride) + (PagesLeft * PixelBytes), rowBytes).CopyTo(pixels.AsSpan((row - PagesTop) * rowBytes));
        }

        return pixels;
    }
}
