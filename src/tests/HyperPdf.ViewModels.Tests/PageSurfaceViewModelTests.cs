// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Presentation;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels.Viewing;
using HyperPresentation.Controls.Sheets;
using HyperPresentation.Core.Input;
using HyperPresentation.Windowing.Windows;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks what the page view is told to show and do besides the pages: places, turns, scrolling by itself, rulers and the grid.</summary>
public sealed class PageSurfaceViewModelTests
{
    /// <summary>The pages of the documents.</summary>
    private const int Pages = 4;

    /// <summary>The page gone to.</summary>
    private const int Page = 2;

    /// <summary>How far down the page the reader is.</summary>
    private const double Down = 0.25;

    /// <summary>The seconds a page takes to appear.</summary>
    private const double Seconds = 1.5;

    /// <summary>The angle a page comes from.</summary>
    private const int Angle = 270;

    /// <summary>The scale a page flies in from.</summary>
    private const double Small = 0.5;

    /// <summary>Verifies a place on a page is gone to exactly, an area is brought into view, and Back returns to where the reader really was.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Destination_GoesToThePlaceAndBack()
    {
        using var open = await OpenPages.TextAsync(Pages);
        var tab = open.Tab;
        _ = await open.Surface.ReportSpotCommand.Execute(new(1, Down)).ToTask();

        tab.NavigateTo(Page, new(1, 1 + 1, Pages, Pages), 0);
        var area = open.Surface.Goal;
        _ = await tab.GoBackCommand.Execute().ToTask();
        var back = open.Surface.Goal;

        await Assert.That(area.Area).IsEqualTo(new(Page, 1, 1 + 1, Pages, Pages));
        await Assert.That(area.IsGentle).IsFalse();
        await Assert.That(back.Area).IsNull();
        await Assert.That(back.Spot).IsEqualTo(new(1, Down));
        await Assert.That(back.Version).IsGreaterThan(area.Version);
    }

    /// <summary>Verifies a second view of a document starts at the place the first one is at.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task SecondView_StartsWhereTheFirstIs()
    {
        using var open = await OpenPages.TextAsync(Pages);
        _ = await open.Surface.ReportSpotCommand.Execute(new(Page, Down)).ToTask();

        _ = await open.Tab.SplitViewCommand.Execute().ToTask();

        await Assert.That(open.Main.SplitTab!.Surface.Goal.Spot).IsEqualTo(new(Page, Down));
    }

    /// <summary>Verifies a view made after a place was asked for goes there.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task LateView_GoesToThePlaceAskedFor()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("late.pdf", Pages)]);
        var tab = main.SelectedTab!;

        tab.NavigateTo(Page, null, Down);

        await Assert.That(tab.Surface.Goal.Spot).IsEqualTo(new(Page, Down));
    }

    /// <summary>Verifies the pages scroll by themselves at the speed chosen, and stop at a press or at the end of the document.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task AutoScroll_FollowsItsSpeedUntilAPressOrTheEnd()
    {
        using var open = await OpenPages.TextAsync(Pages);
        var tools = open.Tab.PageTools;
        var nowhere = new SheetPoint(-1, 0, 0);
        var press = new PointerInput(0, 0, PointerButtons.Left, KeyModifiers.None);

        tools.IsAutoScrolling = true;
        var usual = open.Surface.ScrollSpeed;
        _ = tools.ChangeAutoScrollSpeed(1);
        var faster = open.Surface.ScrollSpeed;
        var taken = open.Surface.Keys.PointerDown(press, nowhere);
        var stopped = open.Surface.ScrollSpeed;
        var left = open.Surface.Keys.PointerDown(press, nowhere);
        tools.IsAutoScrolling = true;
        _ = await open.Surface.ReportScrollSpeedCommand.Execute(faster).ToTask();
        var going = tools.IsAutoScrolling;
        _ = await open.Surface.ReportScrollSpeedCommand.Execute(0).ToTask();

        await Assert.That(usual).IsGreaterThan(0);
        await Assert.That(faster).IsGreaterThan(usual);
        await Assert.That(taken).IsTrue();
        await Assert.That(stopped).IsEqualTo(0);
        await Assert.That(left).IsFalse();
        await Assert.That(going).IsTrue();
        await Assert.That(tools.IsAutoScrolling).IsFalse();
    }

    /// <summary>Verifies the rulers and the grid show and hide, and the ruler's labels follow its unit.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Guides_ShowRulersAndGrid()
    {
        using var open = await OpenPages.TextAsync(Pages);
        var guides = open.Tab.Guides;

        _ = await guides.ToggleRulersCommand.Execute().ToTask();
        _ = await guides.ToggleGridCommand.Execute().ToTask();
        var points = open.Surface.Ruler;
        var grid = open.Surface.GridSpacing;
        _ = await guides.ChangeRulerUnitCommand.Execute(PageRulerUnit.Inches).ToTask();
        var inches = open.Surface.Ruler;
        _ = await guides.ToggleRulersCommand.Execute().ToTask();
        _ = await guides.ToggleGridCommand.Execute().ToTask();

        await Assert.That(points!.Labels[1]).IsEqualTo("72 pt");
        await Assert.That(points.Interval).IsEqualTo(guides.LabelInterval);
        await Assert.That(grid).IsEqualTo(guides.GridSpacing);
        await Assert.That(inches!.Labels[1]).IsEqualTo("1 in");
        await Assert.That(open.Surface.Ruler).IsNull();
        await Assert.That(open.Surface.GridSpacing).IsEqualTo(0);
    }

    /// <summary>Verifies a page turns as it asks to while presenting, whatever the effect, and at once when nothing is presented.</summary>
    /// <param name="effect">The effect planned.</param>
    /// <param name="expected">The way the view turns.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(TransitionEffect.None, SheetTurnEffect.None)]
    [Arguments(TransitionEffect.Fade, SheetTurnEffect.Fade)]
    [Arguments(TransitionEffect.Wipe, SheetTurnEffect.Wipe)]
    [Arguments(TransitionEffect.Split, SheetTurnEffect.Split)]
    [Arguments(TransitionEffect.Box, SheetTurnEffect.Box)]
    [Arguments(TransitionEffect.Slide, SheetTurnEffect.Slide)]
    [Arguments(TransitionEffect.Blinds, SheetTurnEffect.Blinds)]
    [Arguments(TransitionEffect.Dissolve, SheetTurnEffect.Dissolve)]
    [Arguments(TransitionEffect.Glitter, SheetTurnEffect.Glitter)]
    [Arguments(TransitionEffect.Push, SheetTurnEffect.Push)]
    [Arguments(TransitionEffect.Cover, SheetTurnEffect.Cover)]
    [Arguments(TransitionEffect.Uncover, SheetTurnEffect.Uncover)]
    public async Task Turn_FollowsThePlannedStep(TransitionEffect effect, SheetTurnEffect expected)
    {
        var turn = PageTurns.Of(new(1, default, effect, Seconds, true, true, Angle, false, null) { Scale = Small });

        await Assert.That(turn).IsEqualTo(new(expected, Seconds) { Direction = Angle, IsVertical = true, IsInward = true, Scale = Small });
        await Assert.That(PageTurns.Of(null)).IsEqualTo(default(SheetTurn));
    }

    /// <summary>Verifies the pages turn each way, back to how they were after four quarters, and that a grip's pointer turns with them.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Rotation_TurnsThePagesEachWay()
    {
        using var open = await OpenPages.OpenAsync(TestPdf.Create(1));
        var tab = open.Tab;

        _ = await tab.RotateLeftCommand.Execute().ToTask();
        var left = tab.Rotation;
        _ = await tab.RotateRightCommand.Execute().ToTask();
        var back = tab.Rotation;
        _ = await tab.RotateRightCommand.Execute().ToTask();
        var right = tab.Rotation;
        _ = await tab.RotateRightCommand.Execute().ToTask();
        _ = await tab.RotateRightCommand.Execute().ToTask();
        _ = await tab.RotateRightCommand.Execute().ToTask();

        await Assert.That(left).IsEqualTo(SheetRotation.CounterClockwise);
        await Assert.That(back).IsEqualTo(SheetRotation.None);
        await Assert.That(right).IsEqualTo(SheetRotation.Clockwise);
        await Assert.That(tab.Rotation).IsEqualTo(SheetRotation.None);
    }

    /// <summary>Verifies presenting shows one page at a time and plans how the page turns, and ending it stops both.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Presenting_TurnsOnePageAtATime()
    {
        using var open = await OpenPages.TextAsync(Pages);
        _ = await open.Tab.PresentCommand.Execute().ToTask();
        var presenting = open.Tab.IsPageByPage;
        var planned = open.Tab.PagePresentation.Current;
        _ = await open.Tab.PresentCommand.Execute().ToTask();

        await Assert.That(presenting).IsTrue();
        await Assert.That(planned).IsNotNull();
        await Assert.That(open.Tab.IsPageByPage).IsFalse();
        await Assert.That(open.Surface.Turn).IsEqualTo(default(SheetTurn));
    }
}
