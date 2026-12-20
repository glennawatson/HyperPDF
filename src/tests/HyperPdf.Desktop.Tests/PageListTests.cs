// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Windows.Input;
using HyperPdf.Desktop.Views;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels;
using HyperPdf.ViewModels.Sidebar;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Core.Input;
using HyperPresentation.Rendering.Cpu;
using HyperPresentation.Windowing.Windows;
using Microsoft.Extensions.Logging.Abstractions;

namespace HyperPdf.Desktop.Tests;

/// <summary>Checks that the Pages list keeps the page being read in view, and that its scroll bar can be dragged.</summary>
public sealed class PageListTests
{
    /// <summary>The pages of the document, many more than the list shows.</summary>
    private const int Pages = 40;

    /// <summary>How far in from the list's right edge its scroll bar is pressed.</summary>
    private const int OnBar = 5;

    /// <summary>How far down the list its first tile, and the top of the scroll bar, is.</summary>
    private const int NearTop = 8;

    /// <summary>The longest wait for the list to take the page being read.</summary>
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    /// <summary>Verifies that going to the last page scrolls the list to it, unless the reader turned that off.</summary>
    /// <param name="follows">Whether the list follows the page being read.</param>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public Task GoingToAPage_ScrollsTheListToIt(bool follows, CancellationToken cancellationToken) =>
        WithListAsync(
            $"page-list-{(follows ? "follows" : "stays")}.png",
            async (main, _) =>
            {
                var tab = main.SelectedTab!;
                tab.SidePanel.FollowsPage = follows;
                ((ICommand)tab.LastPageCommand).Execute(null);
                await Assert.That(() => tab.SelectedPageTile).WaitsFor(static page => page.IsEqualTo(Pages - 1), Limit, cancellationToken: cancellationToken);
            },
            async (_, _, list) =>
            {
                await Assert.That(list.SelectedIndex).IsEqualTo(Pages - 1);
                await Assert.That(list.RowViewState.Scroll > 0).IsEqualTo(follows);
            },
            cancellationToken);

    /// <summary>Verifies that the first page is marked in the list as soon as the document is open.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task OpenedDocument_MarksItsFirstPage(CancellationToken cancellationToken) =>
        WithListAsync(
            "page-list-opened.png",
            static (_, _) => Task.CompletedTask,
            static async (_, _, list) =>
            {
                await Assert.That(list.Tiles.Count).IsEqualTo(Pages);
                await Assert.That(list.SelectedIndex).IsEqualTo(0);
            },
            cancellationToken);

    /// <summary>Verifies that dragging the list's scroll bar scrolls it and leaves the page being read alone.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task DraggingTheScrollBar_ScrollsTheListOnly(CancellationToken cancellationToken) =>
        WithListAsync(
            "page-list-dragged.png",
            static (_, _) => Task.CompletedTask,
            static async (main, host, list) =>
            {
                var x = (int)list.Bounds.Right - OnBar;
                _ = ElementInput.PointerDown(host, Pointer(x, (int)list.Bounds.Y + NearTop));
                _ = ElementInput.PointerMoved(host, Pointer(x, (int)list.Bounds.Bottom));
                _ = ElementInput.PointerUp(host, Pointer(x, (int)list.Bounds.Bottom));

                await Assert.That(list.RowViewState.Scroll).IsGreaterThan(list.Bounds.Height);
                await Assert.That(main.SelectedTab!.CurrentPageIndex).IsEqualTo(0);
            },
            cancellationToken);

    /// <summary>Opens a long document with its Pages list shown.</summary>
    /// <param name="picture">The name of the picture of the window.</param>
    /// <param name="act">What to do once the window is laid out.</param>
    /// <param name="check">The check, once the window is drawn.</param>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task that ends once the check is done.</returns>
    private static Task WithListAsync(
        string picture,
        Func<MainViewModel, ElementHost, Task> act,
        Func<MainViewModel, ElementHost, TileView, Task> check,
        CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithMainAsync(
            TestPdf.Create(Pages),
            async (main, token) =>
            {
                using var backend = new CpuRenderBackend(static (_, _, _) => { });
                backend.Resize(new(ViewPictures.Width, ViewPictures.Height));
                var tab = main.SelectedTab!;
                tab.SidebarMode = SidebarMode.Thumbnails;
                tab.SidebarVisible = true;
                var view = new MainView();
                using var bindings = view.Bind(main, NullLogger.Instance);
                await ViewPictures.DrawAsync(
                    backend,
                    view.Content,
                    picture,
                    host => act(main, host),
                    host => check(main, host, (TileView)ShownRows.Find(view.Content)!),
                    token);
            },
            cancellationToken);

    /// <summary>Makes a pointer with the left button.</summary>
    /// <param name="x">Its x.</param>
    /// <param name="y">Its y.</param>
    /// <returns>The pointer.</returns>
    private static PointerInput Pointer(int x, int y) => new(x, y, PointerButtons.Left, KeyModifiers.None);
}
