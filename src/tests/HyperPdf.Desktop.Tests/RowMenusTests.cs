// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Desktop.Views;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels.Sidebar;
using HyperPdf.ViewModels.Viewing;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Core.Input;
using HyperPresentation.Rendering.Cpu;
using HyperPresentation.Windowing.Windows;
using Microsoft.Extensions.Logging.Abstractions;

namespace HyperPdf.Desktop.Tests;

/// <summary>Right-clicks the rows of the side panel and the headers of the tabs in a drawn window, and ticks pages while organising.</summary>
public sealed class RowMenusTests
{
    /// <summary>The page ticked, and the row right-clicked.</summary>
    private const int Second = 1;

    /// <summary>How far into a list its first row is safely pressed.</summary>
    private const int IntoFirstRow = 12;

    /// <summary>The place of the entry that moves a tab later in a tab's menu.</summary>
    private const int MoveLaterEntry = 8;

    /// <summary>Verifies a right press on a row of a panel opens a menu about that row, with its icons.</summary>
    /// <param name="mode">The panel.</param>
    /// <param name="first">The words of the menu's first entry.</param>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(SidebarMode.Thumbnails, "Select Only This Page")]
    [Arguments(SidebarMode.Outline, "_Go to This Bookmark")]
    [Arguments(SidebarMode.Tags, "_Edit This Tag…")]
    public Task RightPressOnARow_OpensItsMenu(SidebarMode mode, string first, CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithMainAsync(
            mode == SidebarMode.Tags ? StructuredTestPdf.CreateTagged() : TestPdf.Create(Second + Second + Second),
            async (main, token) =>
            {
                using var backend = new CpuRenderBackend(static (_, _, _) => { });
                backend.Resize(new(ViewPictures.Width, ViewPictures.Height));
                var tab = main.SelectedTab!;
                tab.SidebarMode = mode;
                tab.SidebarVisible = true;
                var view = new MainView();
                using var bindings = view.Bind(main, NullLogger.Instance);
                ElementHost? window = null;
                var usable = false;
                await ViewPictures.DrawAsync(
                    backend,
                    view.Content,
                    $"row-menu-{mode}.png",
                    host =>
                    {
                        window = host;
                        var list = FindRows(view.Content)!;
                        _ = Press(host, list.Bounds.X + IntoFirstRow, list.Bounds.Y + IntoFirstRow, PointerButtons.Right);
                        usable = host.IsMenuOpen && host.Menus[0].At(0)!.IsEnabled;
                    },
                    token);

                await Assert.That(window!.IsMenuOpen).IsTrue();
                await Assert.That(tab.SidebarRows.Menu[0].Header).IsEqualTo(first);
                await Assert.That(usable).IsTrue();
            },
            cancellationToken);

    /// <summary>Verifies a tab's menu moves the tab it was opened on, though another is shown, and dragging asks for the same move.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task RightPressOnATab_OpensTheMenuOfThatTab(CancellationToken cancellationToken) =>
        TwoTabs.WithAsync(
            static async (main, token) =>
            {
                using var backend = new CpuRenderBackend(static (_, _, _) => { });
                backend.Resize(new(ViewPictures.Width, ViewPictures.Height));
                var first = main.Tabs[0];
                var shown = main.SelectedTab;
                var view = new MainView();
                using var bindings = view.Bind(main, NullLogger.Instance);
                var earlier = true;
                var later = false;
                await ViewPictures.DrawAsync(
                    backend,
                    view.Content,
                    "tab-menu.png",
                    host =>
                    {
                        var header = TabStrip.TabBounds(host.Look, view.Tabs, 0);
                        _ = Press(host, header.X + IntoFirstRow, header.Y + IntoFirstRow, PointerButtons.Right);
                        earlier = host.Menus[0].At(MoveLaterEntry - 1)!.IsEnabled;
                        later = host.Menus[0].At(MoveLaterEntry)!.IsEnabled;
                    },
                    token);
                var entry = main.TabHeaders.Menu[MoveLaterEntry];
                await Assert.That(entry.Parameter).IsSameReferenceAs(first);
                await Assert.That(earlier).IsFalse();
                await Assert.That(later).IsTrue();

                entry.Command!.Execute(entry.Parameter);
                var moved = main.Tabs.IndexOf(first);
                view.Tabs.RequestReorder((TabPage)view.Tabs.Children[Second], Second, 0);

                await Assert.That(moved).IsEqualTo(Second);
                await Assert.That(main.Tabs.IndexOf(first)).IsEqualTo(0);
                await Assert.That(main.SelectedTab).IsSameReferenceAs(shown);
            },
            cancellationToken);

    /// <summary>Verifies pages have boxes only while organising, and that ticking one selects its page.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task TickedPages_AreTheSelectedPages(CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithTabAsync(
            static async (tab, _) =>
            {
                var view = new DocumentTabView();
                using var bindings = view.Bind(tab, NullLogger.Instance);
                var reading = view.PageList.IsMultiSelect;

                tab.Pages.ToggleOrganising();
                view.PageList.Toggle(Second);

                await Assert.That(reading).IsFalse();
                await Assert.That(view.PageList.IsMultiSelect).IsTrue();
                await Assert.That(tab.Pages.SelectedPages).IsEquivalentTo([0, Second]);

                tab.Pages.SelectPages([Second]);

                await Assert.That(view.PageList.CheckedIndices).IsEquivalentTo([Second]);
            },
            cancellationToken);

    /// <summary>Finds the first shown list, tree or tile view.</summary>
    /// <param name="element">Where to look.</param>
    /// <returns>The list, or <see langword="null"/>.</returns>
    private static IElement? FindRows(IElement element)
    {
        if (!element.IsVisible)
        {
            return null;
        }

        if (element is IRowView or ListView)
        {
            return element;
        }

        if (element is not IPanel panel)
        {
            return null;
        }

        foreach (var child in panel.Children)
        {
            if ((panel is not TabView tabs || tabs.SelectedPage == child) && FindRows(child) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>Presses a button of the pointer.</summary>
    /// <param name="host">The window.</param>
    /// <param name="x">Across.</param>
    /// <param name="y">Down.</param>
    /// <param name="button">The button.</param>
    /// <returns><see langword="true"/> when the press was used.</returns>
    private static bool Press(ElementHost host, double x, double y, PointerButtons button) =>
        ElementInput.Handle(host, new(WindowEventKind.PointerDown, (int)x, (int)y, (uint)button, 0));
}
