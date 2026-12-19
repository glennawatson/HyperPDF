// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.ViewModels.Viewing;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Tests the commands of keys whose meaning depends on what the reader is doing.</summary>
public sealed class KeyCommandTests
{
    /// <summary>The pages of the test document.</summary>
    private const int Pages = 4;

    /// <summary>How long a wait for a command's effect may last.</summary>
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);

    /// <summary>How often a wait looks at its condition.</summary>
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(10);

    /// <summary>The selection of the first page.</summary>
    private static readonly int[] FirstPage = [0];

    /// <summary>Verifies that leaving the full view ends reading mode and then has nothing left to do.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task LeaveFullView_WhileReading_EndsReading(CancellationToken cancellationToken)
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        var tab = await OpenAsync(test, main, "leave-reading.pdf");
        _ = await tab.ReadModeCommand.Execute().ToTask(cancellationToken);
        await Assert.That(tab.IsReading).IsTrue();

        // A command that is still finishing cannot be started again, which would drop the one leaving reading starts, so wait for it to finish.
        await WaitUntilAsync(() => ((System.Windows.Input.ICommand)tab.ReadModeCommand).CanExecute(null), cancellationToken);
        _ = await tab.LeaveFullViewCommand.Execute().ToTask(cancellationToken);

        // The command ends reading through another command, which a slow runner may finish after this one returns.
        await WaitUntilAsync(() => !tab.IsReading, cancellationToken);

        await Assert.That(tab.IsReading).IsFalse();
        await Assert.That(((System.Windows.Input.ICommand)tab.LeaveFullViewCommand).CanExecute(null)).IsFalse();
    }

    /// <summary>Verifies that leaving the full view ends a presentation.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task LeaveFullView_WhilePresenting_StopsPresenting(CancellationToken cancellationToken)
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        var tab = await OpenAsync(test, main, "leave-presenting.pdf");
        _ = await tab.PresentCommand.Execute().ToTask(cancellationToken);
        await Assert.That(tab.IsPresenting).IsTrue();
        await WaitUntilAsync(() => ((System.Windows.Input.ICommand)tab.StopPresentingCommand).CanExecute(null), cancellationToken);

        _ = await tab.LeaveFullViewCommand.Execute().ToTask(cancellationToken);
        await WaitUntilAsync(() => !tab.IsPresenting, cancellationToken);

        await Assert.That(tab.IsPresenting).IsFalse();
    }

    /// <summary>Verifies that the keys for the chosen list entry do nothing while the side panel is hidden.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task SelectionKeys_WithTheSidePanelHidden_LeaveThePagesAlone()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        var tab = await OpenAsync(test, main, "hidden-panel.pdf");
        tab.SidebarMode = SidebarMode.Thumbnails;
        tab.SidebarVisible = false;
        tab.Pages.SelectPages([0]);

        Run(tab.RemoveSelectionCommand);
        Run(tab.RenameSelectionCommand);
        Run(tab.MoveSelectionUpCommand);
        Run(tab.MoveSelectionDownCommand);
        Run(tab.NestSelectionCommand);
        Run(tab.UnnestSelectionCommand);

        await Assert.That(tab.PageCount).IsEqualTo(Pages);
        await Assert.That(tab.Pages.SelectedPages).IsEquivalentTo(FirstPage);
    }

    /// <summary>Verifies that the keys for the chosen list entry reach the side panel's own commands in every mode, and do nothing in a mode with no such commands.</summary>
    /// <param name="mode">The side panel's mode.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(SidebarMode.Outline)]
    [Arguments(SidebarMode.Tags)]
    [Arguments(SidebarMode.Thumbnails)]
    [Arguments(SidebarMode.Annotations)]
    public async Task SelectionKeys_WithTheSidePanelShown_ReachTheModesCommands(SidebarMode mode)
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        var tab = await OpenAsync(test, main, "shown-panel.pdf");
        tab.SidebarMode = mode;
        tab.SidebarVisible = true;
        tab.Pages.SelectPages([0]);

        Run(tab.RemoveSelectionCommand);
        Run(tab.RenameSelectionCommand);
        Run(tab.MoveSelectionUpCommand);
        Run(tab.MoveSelectionDownCommand);
        Run(tab.NestSelectionCommand);
        Run(tab.UnnestSelectionCommand);

        await Assert.That(tab.PageCount).IsEqualTo(Pages);
    }

    /// <summary>Verifies that the keys for moving a page do nothing while the page's own content is edited.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task MoveSelectionKeys_WhileEditingContent_LeavePageOrderAlone()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        var tab = await OpenAsync(test, main, "edit-content-keys.pdf");
        tab.SidebarMode = SidebarMode.Thumbnails;
        tab.SidebarVisible = true;
        tab.Pages.SelectPages([1]);
        _ = await tab.ContentEdit.ToggleEditingCommand.Execute().ToTask();

        Run(tab.MoveSelectionUpCommand);
        Run(tab.MoveSelectionDownCommand);
        Run(tab.RemoveSelectionCommand);
        Run(tab.UndoCommand);
        Run(tab.RedoCommand);

        await Assert.That(tab.PageCount).IsEqualTo(Pages);
    }

    /// <summary>Verifies that the keys that switch a tool on reach the tool: Focus Mode, content editing and Read Aloud each change their state.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ToolKeys_SwitchTheirTools()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        var tab = await OpenAsync(test, main, "tool-keys.pdf");

        Run(tab.ToggleFocusModeCommand);
        var focus = tab.FocusMode.IsOn;
        Run(tab.ToggleContentEditingCommand);
        var editing = tab.ContentEdit.IsEditing;
        Run(tab.ToggleFillAndSignCommand);
        Run(tab.ToggleReadAloudCommand);

        await Assert.That(focus).IsTrue();
        await Assert.That(editing).IsTrue();
        await Assert.That(tab.ReadAloud.IsOpen).IsTrue();
    }

    /// <summary>Verifies that undo and redo run when there is nothing to take back.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task UndoAndRedo_WithNothingDone_LeaveTheDocumentUnchanged()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        var tab = await OpenAsync(test, main, "nothing-done.pdf");

        Run(tab.UndoCommand);
        Run(tab.RedoCommand);

        await Assert.That(tab.PageCount).IsEqualTo(Pages);
        await Assert.That(tab.HasUnsavedChanges).IsFalse();
    }

    /// <summary>Opens a document and gives back its tab.</summary>
    /// <param name="test">The services.</param>
    /// <param name="main">The window.</param>
    /// <param name="name">The document's file name.</param>
    /// <returns>The tab.</returns>
    private static async Task<DocumentTabViewModel> OpenAsync(TestServices test, MainViewModel main, string name)
    {
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument(name, Pages)]);
        return main.SelectedTab!;
    }

    /// <summary>Waits until a condition holds, or until the wait limit passes, when the assertion that follows reports it.</summary>
    /// <param name="condition">The condition.</param>
    /// <param name="cancellationToken">Ends the wait early.</param>
    /// <returns>A task that completes when the condition holds or the limit passes.</returns>
    private static async Task WaitUntilAsync(Func<bool> condition, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(WaitLimit);
        using var timer = new PeriodicTimer(PollInterval);
        try
        {
            while (!condition())
            {
                _ = await timer.WaitForNextTickAsync(limit.Token);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // The condition did not hold within the limit; the assertion after the wait reports it.
        }
    }

    /// <summary>Runs a command as its key does.</summary>
    /// <param name="command">The command.</param>
    private static void Run(ReactiveCommand<RxVoid, RxVoid> command) => Signal.Return(RxVoid.Default).InvokeCommand(command).Dispose();
}
