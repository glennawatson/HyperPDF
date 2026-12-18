// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Geometry;
using HyperPdf.ViewModels.Viewing;
using HyperPresentation.Controls.Sheets;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks the marks a tab gives its page view and what a click on a page does.</summary>
public sealed class PageMarksTests
{
    /// <summary>The pages of the documents.</summary>
    private const int Pages = 2;

    /// <summary>A word on every page of the generated documents.</summary>
    private const string SearchWord = "quick";

    /// <summary>Half, to find the middle of a line.</summary>
    private const double Half = 0.5;

    /// <summary>Where a dragged box starts, across and down, in page units.</summary>
    private const double BoxStart = 20;

    /// <summary>Where a dragged box ends, across and down, in page units.</summary>
    private const double BoxEnd = 120;

    /// <summary>How far inside a word's edges a drag starts and ends, in page units.</summary>
    private const double Inside = 1;

    /// <summary>The address the test link goes to.</summary>
    private const string Address = "https://example.org/";

    /// <summary>The selected line the test link covers.</summary>
    private static readonly Dictionary<int, List<PageRect>> LinkedLine = new() { [0] = [new(72, 100, 200, 14)] };

    /// <summary>A point inside the test link.</summary>
    private static readonly SheetPoint OnTheLink = new(0, 80, 105);

    /// <summary>A point on the first page, below the test link.</summary>
    private static readonly SheetPoint OffTheLink = new(0, 300, 400);

    /// <summary>The eight bytes every PNG file starts with.</summary>
    private static readonly byte[] PngSignature = [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Verifies that a tab whose search and reading aloud are unused marks nothing.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task UnusedParts_MarkNothing()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("plain.pdf", Pages)]);

        await Assert.That(main.SelectedTab!.PageMarks).IsEmpty();
        await Assert.That(PageMarkLists.Build(null, null)).IsEmpty();
    }

    /// <summary>Verifies that a search marks every area of every match, the match in hand as current, and closing it takes the marks away.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Search_MarksEveryMatchAndTheOneInHand()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("search.pdf", Pages)]);
        var tab = main.SelectedTab!;
        var search = tab.Search;
        search.Open();
        search.Query = SearchWord;
        _ = await TestWait.UntilAsync(() => search.Results.Count >= Pages && !search.IsSearching);
        search.Next();
        var current = search.CurrentHit!;
        var areas = search.Results.Sum(static result => result.Hit?.Bounds.Length ?? 0);
        var marks = tab.PageMarks;
        var currentMarks = marks.Where(static mark => mark.Kind == SheetMarkKind.Current).ToArray();
        search.Close();

        await Assert.That(marks.Length).IsEqualTo(areas);
        await Assert.That(currentMarks.Length).IsEqualTo(current.Bounds.Length);
        await Assert.That(currentMarks[0].Sheet).IsEqualTo(current.Match.PageIndex);
        await Assert.That(currentMarks[0].X).IsEqualTo(current.Bounds[0].Left);
        await Assert.That(currentMarks[0].Y).IsEqualTo(current.Bounds[0].Top);
        await Assert.That(tab.PageMarks).IsEmpty();
    }

    /// <summary>Verifies that a click on a link opens where it goes, and a click beside it, past the last page or on no page does nothing.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Click_FollowsOnlyTheLinkUnderThePoint()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("link.pdf", Pages)]);
        var tab = main.SelectedTab!;
        using var ask = tab.Annotations.PromptInteraction.RegisterHandler(static context => context.SetOutput(Address));
        _ = await tab.Annotations.LinkSelectionCommand.Execute(LinkedLine).ToTask();
        var opened = new List<Uri>();
        using var open = tab.OpenLinkInteraction.RegisterHandler(context =>
        {
            opened.Add(context.Input);
            context.SetOutput(RxVoid.Default);
        });

        SheetPoint[] clicks = [OffTheLink, OnTheLink with { Sheet = -1 }, OnTheLink with { Sheet = Pages }, OnTheLink];
        foreach (var click in clicks)
        {
            _ = await tab.ClickPageCommand.Execute(click).ToTask();
        }

        await Assert.That(opened.Select(static uri => uri.ToString())).IsEquivalentTo([Address]);
    }

    /// <summary>
    /// Verifies a drag over a word with the Select Text tool selects and marks it, the menu and Copy then offer it, a click lets it go,
    /// and with the hand a drag selects nothing.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Drag_SelectsCopiesAndMarksText()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("select.pdf", Pages)]);
        var tab = main.SelectedTab!;
        var search = tab.Search;
        search.Open();
        search.Query = SearchWord;
        _ = await TestWait.UntilAsync(() => search.Results.Count >= Pages && !search.IsSearching);
        var word = search.Results[0].Hit!.Bounds[0];
        var page = search.Results[0].Hit!.Match.PageIndex;
        search.Close();
        var middle = word.Top + (word.Height * Half);
        var span = new SheetSpan(new(page, word.Left + Inside, middle), new(page, word.Right - Inside, middle), true);
        var copied = new List<string>();
        using var copy = tab.CopyTextInteraction.RegisterHandler(context =>
        {
            copied.Add(context.Input);
            context.SetOutput(RxVoid.Default);
        });

        _ = await tab.ChooseOnPagesCommand.Execute(span).ToTask();
        var selected = tab.Selection.GetText(tab.TryGetDocument());
        var marks = tab.PageMarks.Length;
        _ = await tab.CopySelectionCommand.Execute().ToTask();
        _ = await tab.PreparePageMenuCommand.Execute(span.End).ToTask();
        var menu = tab.PageMenu;
        _ = await tab.ClickPageCommand.Execute(OffTheLink).ToTask();
        var afterClick = tab.PageMarks.Length;
        tab.PageTools.PageTool = Markup.PageTool.Hand;
        _ = await tab.ChooseOnPagesCommand.Execute(span).ToTask();

        await Assert.That(selected).Contains(SearchWord, StringComparison.OrdinalIgnoreCase);
        await Assert.That(marks).IsGreaterThan(0);
        await Assert.That(copied).IsEquivalentTo([selected]);
        await Assert.That(ReferenceEquals(menu[0].Command, tab.CopyTextCommand)).IsTrue();
        await Assert.That(afterClick).IsEqualTo(0);
        await Assert.That(tab.Selection.Anchor.Page).IsEqualTo(-1);
    }

    /// <summary>
    /// Verifies a Zoom to Area drag outlines its box while held and zooms to it when let go, and a Snapshot drag saves the box as a
    /// PNG picture.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task BoxTools_ZoomToAndSaveTheArea()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("box.pdf", Pages)]);
        var tab = main.SelectedTab!;
        var start = new SheetPoint(1, BoxStart, BoxStart);
        var end = new SheetPoint(1, BoxEnd, BoxEnd);
        var saved = Path.Combine(test.Directory, "box.png");
        using var save = tab.PageTools.SaveImageInteraction.RegisterHandler(context => context.SetOutput(saved));

        tab.PageTools.PageTool = Markup.PageTool.ZoomArea;
        _ = await tab.ChooseOnPagesCommand.Execute(new(start, end, false)).ToTask();
        var held = tab.PageMarks;
        _ = await tab.ChooseOnPagesCommand.Execute(new(start, end, true)).ToTask();
        var shown = tab.ShownArea;
        var afterZoom = tab.PageMarks.Length;
        tab.PageTools.PageTool = Markup.PageTool.Snapshot;
        _ = await tab.ChooseOnPagesCommand.Execute(new(start, end, true)).ToTask();
        var picture = await File.ReadAllBytesAsync(saved);

        await Assert.That(held).IsEquivalentTo([new SheetMark(1, BoxStart, BoxStart, BoxEnd - BoxStart, BoxEnd - BoxStart, SheetMarkKind.Outline)]);
        await Assert.That(shown).IsEqualTo(SheetArea.Between(start, end));
        await Assert.That(afterZoom).IsEqualTo(0);
        await Assert.That(picture[..PngSignature.Length]).IsEquivalentTo(PngSignature, TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    /// <summary>
    /// Verifies the right-click menu offers following and copying a link under the point, the page's own entries elsewhere and beside
    /// the pages, and that a disabled entry has no command to run.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task PageMenu_FitsWhatIsUnderThePoint()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("menu.pdf", Pages)]);
        var tab = main.SelectedTab!;
        using var ask = tab.Annotations.PromptInteraction.RegisterHandler(static context => context.SetOutput(Address));
        _ = await tab.Annotations.LinkSelectionCommand.Execute(LinkedLine).ToTask();
        var copied = new List<string>();
        using var copy = tab.CopyTextInteraction.RegisterHandler(context =>
        {
            copied.Add(context.Input);
            context.SetOutput(RxVoid.Default);
        });

        _ = await tab.PreparePageMenuCommand.Execute(OnTheLink).ToTask();
        var linkMenu = tab.PageMenu;
        _ = await tab.PreparePageMenuCommand.Execute(OffTheLink).ToTask();
        var pageMenu = tab.PageMenu;
        _ = await tab.PreparePageMenuCommand.Execute(OnTheLink with { Sheet = -1 }).ToTask();
        var besideMenu = tab.PageMenu;
        var copyEntry = linkMenu[1];
        copyEntry.Command!.Execute(copyEntry.Parameter);
        var back = pageMenu.First(static entry => entry.Parameter is null && entry.Header.Contains("Back", StringComparison.Ordinal));

        await Assert.That(ReferenceEquals(linkMenu[0].Command, tab.FollowLinkCommand)).IsTrue();
        await Assert.That(copied).IsEquivalentTo([Address]);
        await Assert.That(ReferenceEquals(pageMenu[0].Command, tab.ReadAloud.ReadFromPointCommand)).IsTrue();
        await Assert.That(besideMenu.Length).IsEqualTo(pageMenu.Length);
        await Assert.That(back.IsEnabled).IsFalse();
        await Assert.That(back.Command).IsNull();
    }
}
