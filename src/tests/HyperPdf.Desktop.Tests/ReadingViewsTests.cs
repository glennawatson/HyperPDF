// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Geometry;
using HyperPdf.Desktop.Views;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels.Viewing;
using HyperPresentation.Text;
using Microsoft.Extensions.Logging.Abstractions;

namespace HyperPdf.Desktop.Tests;

/// <summary>Binds Focus Mode and the Read Aloud bar to an open document and checks what they show.</summary>
public sealed class ReadingViewsTests
{
    /// <summary>The pages of the two column sample.</summary>
    private const int ArticlePages = 3;

    /// <summary>A paragraph number no sample has.</summary>
    private const int MissingBlock = 9999;

    /// <summary>The longest wait for a page's text.</summary>
    private static readonly TimeSpan TextLimit = TimeSpan.FromSeconds(30);

    /// <summary>The time between checks while waiting.</summary>
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(10);

    /// <summary>Focus Mode takes the pages' place and shows a page's text with the chosen typeface and colours.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task FocusMode_TurnedOn_ShowsTheText(CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithTabAsync(
            static async (tab, token) =>
            {
                var view = new DocumentTabView();
                using var bindings = view.Bind(tab, NullLogger.Instance);
                var pagesBefore = view.Pages.IsVisible;
                tab.FocusMode.IsOn = true;
                var focus = new FocusModeView();
                using var focusBindings = focus.Bind(tab.FocusMode, NullLogger.Instance);
                await WaitForTextAsync(tab, token);
                tab.FocusMode.Font = 1;
                tab.FocusMode.PageColour = 1;

                await Assert.That(pagesBefore).IsTrue();
                await Assert.That(view.Pages.IsVisible).IsFalse();
                await Assert.That(focus.Content.IsVisible).IsTrue();
                await Assert.That(focus.Column.Count).IsGreaterThan(0);
                await Assert.That(focus.Column.FontFamily).IsEqualTo(TextFamily.Serif);
                await Assert.That(focus.Column.Paper).IsNotEqualTo(0U);
                await Assert.That(focus.Place.Text).IsNotEmpty();
            },
            cancellationToken);

    /// <summary>Focus Mode moves a page of text at a time.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task FocusMode_NextPage_ShowsTheNextPage(CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithTabAsync(
            static async (tab, token) =>
            {
                tab.FocusMode.IsOn = true;
                await WaitForTextAsync(tab, token);
                var focus = new FocusModeView();
                using var focusBindings = focus.Bind(tab.FocusMode, NullLogger.Instance);
                focus.Next.Click();

                // The next page is read on another thread after the click, so wait for the whole end state. The view can stop
                // short of putting the block at the very top when the text below it is shorter than the window, which depends on
                // the window and the fonts of the machine, so the view is only checked to have moved on from the first page.
                await WaitUntilAsync(
                    () => tab.FocusMode.ColumnPage == 1 && tab.FocusMode.TopBlock > 0 && focus.Column.FirstVisible > 0,
                    token);

                await Assert.That(tab.FocusMode.ColumnPage).IsEqualTo(1);
                await Assert.That(tab.FocusMode.TopBlock).IsGreaterThan(0);
                await Assert.That(focus.Column.FirstVisible).IsGreaterThan(0);
                await Assert.That(focus.Column.FirstVisible).IsLessThanOrEqualTo(tab.FocusMode.TopBlock);
            },
            cancellationToken);

    /// <summary>Scrolling to a paragraph makes it the top block, and a paragraph that does not exist changes nothing.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task FocusMode_ReachBlock_RecordsTheTopBlock(CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithTabAsync(
            static async (tab, token) =>
            {
                tab.FocusMode.IsOn = true;
                var reach = (System.Windows.Input.ICommand)tab.FocusMode.ReachBlockCommand;

                // The command does nothing for a paragraph the column has not read yet, and the column starts over when the
                // text settles, so ask again on every check until the second paragraph is the top one.
                var reached = -1;
                await WaitUntilAsync(
                    () =>
                    {
                        reach.Execute(1);
                        reached = tab.FocusMode.TopBlock;
                        return reached == 1;
                    },
                    token);
                reach.Execute(MissingBlock);
                var afterMissing = tab.FocusMode.TopBlock;

                await Assert.That(reached).IsEqualTo(1);
                await Assert.That(afterMissing).IsEqualTo(1);
            },
            cancellationToken);

    /// <summary>Choosing a paragraph to read aloud opens the read aloud bar at that paragraph's page.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task FocusMode_ReadBlock_OpensTheReadAloudBar(CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithTabAsync(
            static async (tab, token) =>
            {
                tab.FocusMode.IsOn = true;
                await WaitForTextAsync(tab, token);
                var before = tab.ReadAloud.IsOpen;

                ((System.Windows.Input.ICommand)tab.FocusMode.ReadBlockCommand).Execute(0);
                ((System.Windows.Input.ICommand)tab.FocusMode.ReadBlockCommand).Execute(MissingBlock);

                await Assert.That(before).IsFalse();
                await Assert.That(tab.ReadAloud.IsOpen).IsTrue();
            },
            cancellationToken);

    /// <summary>A jump to a place down a page puts the text nearest that place at the top, not the page's first line.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task FocusMode_JumpDownAPage_ShowsThatPlace(CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithMainAsync(
            TestPdf.CreateArticle(ArticlePages),
            static async (main, token) =>
            {
                var tab = main.SelectedTab!;
                tab.FocusMode.IsOn = true;
                await WaitForTextAsync(tab, token);
                tab.NavigateTo(1, null, 0);

                // The second page is read on another thread after each jump, and the column can start over while the text
                // settles, so each jump waits for the place it asked for.
                await WaitUntilAsync(() => tab.FocusMode.ColumnPage == 1 && tab.FocusMode.TopBlock > 0, token);
                var top = tab.FocusMode.TopBlock;
                tab.NavigateTo(1, null, 1);
                await WaitUntilAsync(() => tab.FocusMode.TopBlock > top, token);
                var bottom = tab.FocusMode.TopBlock;
                tab.NavigateTo(1, new PageRect(0, 0, 1, 1), 1);
                await WaitUntilAsync(() => tab.FocusMode.TopBlock == top, token);
                var area = tab.FocusMode.TopBlock;

                await Assert.That(top).IsGreaterThan(0);
                await Assert.That(bottom).IsGreaterThan(top);
                await Assert.That(area).IsEqualTo(top);
                await Assert.That(tab.FocusMode.ColumnPage).IsEqualTo(1);
            },
            cancellationToken);

    /// <summary>Escape's command leaves Focus Mode when the tab is neither read nor presented.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task LeaveFullView_InFocusMode_ShowsThePages(CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithTabAsync(
            static async (tab, _) =>
            {
                var leave = (System.Windows.Input.ICommand)tab.LeaveFullViewCommand;
                var canBefore = leave.CanExecute(null);
                tab.FocusMode.IsOn = true;
                var canDuring = leave.CanExecute(null);
                leave.Execute(null);

                await Assert.That(canBefore).IsFalse();
                await Assert.That(canDuring).IsTrue();
                await Assert.That(tab.FocusMode.IsOn).IsFalse();
            },
            cancellationToken);

    /// <summary>The Read Aloud bar is out of the way until Read Aloud is opened.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task ReadAloudBar_BeforeReading_IsHidden(CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithTabAsync(
            static async (tab, _) =>
            {
                var bar = new ReadAloudBarView();
                using var bindings = bar.Bind(tab.ReadAloud, NullLogger.Instance);

                await Assert.That(bar.Content.IsVisible).IsFalse();
            },
            cancellationToken);

    /// <summary>Presenting covers the screen, and ending it gives the window back.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task Presenting_CoversTheScreen(CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithMainAsync(
            static async (main, _) =>
            {
                main.SelectedTab!.SetPresenting(true);
                var presenting = main.IsFullScreen;
                main.SelectedTab!.SetPresenting(false);
                var after = main.IsFullScreen;
                main.IsKeptFullScreen = true;

                await Assert.That(presenting).IsTrue();
                await Assert.That(after).IsFalse();
                await Assert.That(main.IsFullScreen).IsTrue();
            },
            cancellationToken);

    /// <summary>Waits until a condition holds, or the limit passes.</summary>
    /// <param name="done">Tells whether the wait is over.</param>
    /// <param name="cancellationToken">Ends the wait early.</param>
    /// <returns>A task that completes when the condition holds or the limit passes; the caller's assertion reports a miss.</returns>
    private static async Task WaitUntilAsync(Func<bool> done, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(TextLimit);
        using var timer = new PeriodicTimer(PollInterval);
        try
        {
            while (!done())
            {
                _ = await timer.WaitForNextTickAsync(limit.Token);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // The condition never held; the caller's assertion reports it.
        }
    }

    /// <summary>Waits until Focus Mode has a page's text.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="cancellationToken">Ends the wait early.</param>
    /// <returns>A task that completes when the text is there.</returns>
    private static async Task WaitForTextAsync(DocumentTabViewModel tab, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(TextLimit);
        using var timer = new PeriodicTimer(PollInterval);
        while (tab.FocusMode.Column.Count == 0)
        {
            _ = await timer.WaitForNextTickAsync(limit.Token);
        }
    }
}
