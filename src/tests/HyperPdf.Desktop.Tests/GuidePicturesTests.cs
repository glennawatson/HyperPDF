// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Windows.Input;
using HyperPdf.Core.Annotations;
using HyperPdf.Desktop.Views;
using HyperPdf.Localisation;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels;
using HyperPdf.ViewModels.Dialogs;
using HyperPdf.ViewModels.Markup;
using HyperPdf.ViewModels.Sidebar;
using HyperPdf.ViewModels.Viewing;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Core.Input;
using HyperPresentation.Rendering.Cpu;
using Microsoft.Extensions.Logging.Abstractions;

namespace HyperPdf.Desktop.Tests;

/// <summary>Draws the window with a garden plan open, as the user guide shows it, and checks each picture shows what it is about.</summary>
public sealed class GuidePicturesTests
{
    /// <summary>The page of the plan that is a form.</summary>
    private const int FormPage = 2;

    /// <summary>The page of the plan that is a map.</summary>
    private const int MapPage = 1;

    /// <summary>The comments in the plan.</summary>
    private const int Comments = 3;

    /// <summary>The part of the window's width, in eighths, that is left of where the page is pressed.</summary>
    private const int PressEighths = 5;

    /// <summary>The parts the window's width is counted in.</summary>
    private const int Eighths = 8;

    /// <summary>Verifies the side panel shows a picture of every page beside the document.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task Reading_ShowsThePagesAndTheirPictures(CancellationToken cancellationToken) =>
        DrawAsync(
            "guide-window.png",
            static (_, _, _) => Task.CompletedTask,
            static async (host, view, main) =>
            {
                await Assert.That(host.IsMenuOpen).IsFalse();
                await Assert.That(view.Organise.IsChecked).IsFalse();
                await Assert.That(main.SelectedTab!.PageTiles.All(static tile => tile.Image is not null)).IsTrue();
            },
            cancellationToken);

    /// <summary>Verifies Alt and its letter opens the Document menu.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task DocumentMenu_OpensFromTheMenuBar(CancellationToken cancellationToken) =>
        DrawAsync(
            "guide-menu.png",
            static async (host, _, _) => await Assert.That(ElementInput.KeyDown(host, new(Key.D, KeyModifiers.Alt))).IsTrue(),
            static async (host, _, _) => await Assert.That(host.IsMenuOpen).IsTrue(),
            cancellationToken);

    /// <summary>Verifies a right press on a page opens the menu about pages.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task RightPressOnAPage_OpensThePageMenu(CancellationToken cancellationToken) =>
        DrawAsync(
            "guide-page-menu.png",
            static async (host, _, _) => await Assert.That(ElementInput.PointerDown(
                host,
                new(ViewPictures.Width * PressEighths / Eighths, ViewPictures.Height >> 1, PointerButtons.Right, KeyModifiers.None))).IsTrue(),
            static async (host, _, main) =>
            {
                await Assert.That(host.IsMenuOpen).IsTrue();
                await Assert.That(main.SelectedTab!.PageMenu.Where(static entry => entry.Kind == MenuEntryKind.Item)).All(static entry => entry.Icon is not null);
            },
            cancellationToken);

    /// <summary>Verifies the Organise button opens the bar of page tools and gives the pages boxes to tick.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task Organise_ShowsThePageTools(CancellationToken cancellationToken) =>
        DrawAsync(
            "guide-organise.png",
            (_, view, main) =>
            {
                view.Organise.Click();
                return TwoTabs.WaitAsync(() => main.SelectedTab!.Pages.IsOrganising, cancellationToken);
            },
            static async (_, view, main) =>
            {
                await Assert.That(view.Organise.IsChecked).IsTrue();
                await Assert.That(main.SelectedTab!.Pages.IsOrganising).IsTrue();
            },
            cancellationToken);

    /// <summary>Verifies the Focus button puts the document's text in the pages' place, down to the bottom of the window, under the label of its page.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task Focus_ShowsTheText(CancellationToken cancellationToken) =>
        DrawAsync(
            "guide-focus.png",
            (_, view, main) =>
            {
                view.Focus.Click();
                return TwoTabs.WaitAsync(() => main.SelectedTab!.FocusMode.Column.Count > 0, cancellationToken);
            },
            static async (_, view, main) =>
            {
                await Assert.That(view.Focus.IsChecked).IsTrue();
                await Assert.That(main.SelectedTab!.FocusMode.IsOn).IsTrue();
                await Assert.That((await main.SelectedTab.FocusMode.Column.LoadAsync(0, CancellationToken.None))[0].Text).IsEqualTo(ResourceCatalog.UiText.Format("Page {0}", 1));
                await Assert.That(FindText(view.Content)!.Bounds.Bottom).IsEqualTo(ViewPictures.Height);
            },
            cancellationToken);

    /// <summary>Verifies the Annotate button opens its tools, and the side panel lists the comments in the document.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task Annotate_ShowsItsToolsAndTheComments(CancellationToken cancellationToken) =>
        DrawAsync(
            "guide-annotate.png",
            (_, view, main) =>
            {
                view.Annotate.Click();
                main.SelectedTab!.SidebarMode = SidebarMode.Annotations;
                return TwoTabs.WaitAsync(() => main.SelectedTab.Annotations.Items.Count > 0, cancellationToken);
            },
            static async (_, view, main) =>
            {
                await Assert.That(view.Annotate.IsChecked).IsTrue();
                await Assert.That(main.SelectedTab!.Annotations.Items.Count).IsEqualTo(Comments);
            },
            cancellationToken);

    /// <summary>Verifies the Fill and Sign button opens its tools over the form.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task FillAndSign_ShowsItsToolsOverTheForm(CancellationToken cancellationToken) =>
        DrawAsync(
            "guide-fill-and-sign.png",
            (_, view, main) =>
            {
                view.FillAndSign.Click();
                return GoToAsync(main, FormPage, cancellationToken);
            },
            static async (_, view, main) =>
            {
                await Assert.That(view.FillAndSign.IsChecked).IsTrue();
                await Assert.That(main.SelectedTab!.CurrentPageIndex).IsEqualTo(FormPage);
            },
            cancellationToken);

    /// <summary>Verifies the Edit button opens the tools that change the page itself.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task Edit_ShowsItsTools(CancellationToken cancellationToken) =>
        DrawAsync(
            "guide-edit.png",
            static (_, view, _) =>
            {
                view.Edit.Click();
                return Task.CompletedTask;
            },
            static async (_, view, _) => await Assert.That(view.Edit.IsChecked).IsTrue(),
            cancellationToken);

    /// <summary>Verifies the Measure button opens its tools over the map.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task Measure_ShowsItsToolsOverTheMap(CancellationToken cancellationToken) =>
        DrawAsync(
            "guide-measure.png",
            (_, view, main) =>
            {
                view.Measure.Click();
                return GoToAsync(main, MapPage, cancellationToken);
            },
            static async (_, view, _) => await Assert.That(view.Measure.IsChecked).IsTrue(),
            cancellationToken);

    /// <summary>Verifies the Read Aloud button opens its controls.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task ReadAloud_ShowsItsControls(CancellationToken cancellationToken) =>
        DrawAsync(
            "guide-read-aloud.png",
            static (_, view, _) =>
            {
                view.ReadAloud.Click();
                return Task.CompletedTask;
            },
            static async (_, view, _) => await Assert.That(view.ReadAloud.IsChecked).IsTrue(),
            cancellationToken);

    /// <summary>Verifies a search marks its matches on the page and lists them at the side.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task Find_ListsWhatItFound(CancellationToken cancellationToken) =>
        DrawAsync(
            "guide-find.png",
            (_, view, main) =>
            {
                view.Find.Click();
                var tab = main.SelectedTab!;
                tab.Search.Query = "beds";
                tab.SidebarMode = SidebarMode.Search;
                return TwoTabs.WaitAsync(() => tab.Search is { IsSearching: false, CurrentIndex: >= 0 }, cancellationToken);
            },
            static async (_, view, main) =>
            {
                await Assert.That(view.Find.IsChecked).IsTrue();
                await Assert.That(main.SelectedTab!.Search.CurrentIndex).IsEqualTo(0);
            },
            cancellationToken);

    /// <summary>Verifies Split View shows two places in the document at once.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task SplitView_ShowsTwoPlaces(CancellationToken cancellationToken) =>
        DrawAsync(
            "guide-split-view.png",
            static (_, _, main) =>
            {
                ((ICommand)main.SelectedTab!.SplitViewCommand).Execute(null);
                return Task.CompletedTask;
            },
            static async (_, view, _) => await Assert.That(view.SplitPane.IsVisible).IsTrue(),
            cancellationToken);

    /// <summary>Verifies Protect with Password asks for its choices over the document.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task Protect_AsksForItsChoices(CancellationToken cancellationToken) =>
        DrawAsync(
            "guide-protect.png",
            (host, _, main) =>
            {
                ((ICommand)main.SelectedTab!.Copies.Protect.RunCommand).Execute(null);
                return TwoTabs.WaitAsync(() => host.Dialog is not null, cancellationToken);
            },
            static async (host, _, _) => await Assert.That(host.Dialog).IsNotNull(),
            cancellationToken);

    /// <summary>Verifies the signature window shows a typed signature.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Signature_IsShownAsItIsTyped(CancellationToken cancellationToken)
    {
        var view = new SignatureMarkView();
        var mark = new SignatureMarkViewModel(SignatureMarkKind.Signature, null, static _ => null) { Style = SignatureMarkStyle.Typed, Text = "Sam Rivers" };
        using var bindings = view.Bind(mark, NullLogger.Instance);
        await DrawAsync(
            "guide-signature.png",
            async (host, _, main) =>
            {
                host.ShowDialog(view.Content);
                await GoToAsync(main, FormPage, cancellationToken);
            },
            async (_, _, _) => await Assert.That(mark.Preview).IsNotNull(),
            cancellationToken);
    }

    /// <summary>Goes to a page and waits until it is the one shown.</summary>
    /// <param name="main">The window's view model.</param>
    /// <param name="page">The page.</param>
    /// <param name="cancellationToken">Ends the wait early.</param>
    /// <returns>A task that completes when the page is shown.</returns>
    private static Task GoToAsync(MainViewModel main, int page, CancellationToken cancellationToken)
    {
        var tab = main.SelectedTab!;
        tab.GoToPage(page);
        return TwoTabs.WaitAsync(() => tab.SelectedPageTile == page, cancellationToken);
    }

    /// <summary>Opens the plan with the page pictures beside it, acts on the window, draws it, then checks it.</summary>
    /// <param name="file">The picture's file name.</param>
    /// <param name="act">What to do once the pages are on screen.</param>
    /// <param name="check">The check.</param>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task that completes when the check is done.</returns>
    private static Task DrawAsync(string file, Func<ElementHost, MainView, MainViewModel, Task> act, Func<ElementHost, MainView, MainViewModel, Task> check, CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithMainAsync(
            GuideDocument.Create(),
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
                    file,
                    async host =>
                    {
                        await SettleAsync(backend, host, main, token);
                        await act(host, view, main);
                        await SettleAsync(backend, host, main, token);
                    },
                    host => check(host, view, main),
                    token);
            },
            cancellationToken);

    /// <summary>Finds the column of text in view.</summary>
    /// <param name="element">Where to look.</param>
    /// <returns>The column, or <see langword="null"/>.</returns>
    private static BlockList? FindText(IElement element)
    {
        if (!element.IsVisible || element is BlockList)
        {
            return element as BlockList;
        }

        return element is IPanel panel
            ? panel.Children.Select(FindText).FirstOrDefault(static found => found is { IsVisible: true })
            : null;
    }

    /// <summary>Draws the window until its pages and their pictures in the side panel are rendered.</summary>
    /// <param name="backend">The software backend to draw on.</param>
    /// <param name="host">The window.</param>
    /// <param name="main">The window's view model.</param>
    /// <param name="cancellationToken">Ends the wait early.</param>
    /// <returns>A task that completes when nothing is still on its way.</returns>
    private static async Task SettleAsync(CpuRenderBackend backend, ElementHost host, MainViewModel main, CancellationToken cancellationToken)
    {
        // Drawing the side panel is what asks for the pictures of the pages in view.
        var tab = main.SelectedTab!;
        await ViewPictures.SettleAsync(backend, host, tab.Services.SheetRenderer, cancellationToken);
        await TwoTabs.WaitAsync(() => tab.PageTiles.All(static tile => tile.Image is not null), cancellationToken);
        await ViewPictures.SettleAsync(backend, host, tab.Services.SheetRenderer, cancellationToken);
    }
}
