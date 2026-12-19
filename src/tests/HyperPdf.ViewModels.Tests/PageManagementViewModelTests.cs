// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Engine;
using HyperPdf.TestAssets;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Tests the tools that move, turn, copy, add and take out pages.</summary>
public sealed class PageManagementViewModelTests
{
    /// <summary>The pages of the starting document.</summary>
    private const int StartPages = 4;

    /// <summary>The pages of a file that is added.</summary>
    private const int AddedPages = 2;

    /// <summary>The chosen pages move one place along and back, and undo and redo follow.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task MovesPagesAlongAndBack(CancellationToken token)
    {
        using var pages = await OpenPages.OpenAsync(TestPdf.Create(StartPages));
        var tools = pages.Tab.Pages;
        tools.SelectPages([0, 1]);

        _ = await tools.MoveLaterCommand.Execute().ToTask(token);
        var later = tools.SelectedPages.ToArray();
        _ = await tools.MoveEarlierCommand.Execute().ToTask(token);
        var earlier = tools.SelectedPages.ToArray();
        _ = await tools.UndoCommand.Execute().ToTask(token);
        _ = await tools.RedoCommand.Execute().ToTask(token);
        _ = await tools.Move(StartPages).ToTask(token);

        await Assert.That(later).IsEquivalentTo([1, 1 + 1]);
        await Assert.That(earlier).IsEquivalentTo([0, 1]);
        await Assert.That(tools.CanUndo).IsTrue();
        await Assert.That(pages.Tab.PageCount).IsEqualTo(StartPages);
    }

    /// <summary>A copy of the chosen page is put after it and chosen, and deleting it goes back to the page before.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task CopiesAndDeletesPages(CancellationToken token)
    {
        using var pages = await OpenPages.OpenAsync(TestPdf.Create(StartPages));
        var tools = pages.Tab.Pages;
        tools.SelectPages([0]);

        _ = await tools.RotateCounterclockwiseCommand.Execute().ToTask(token);
        _ = await tools.DuplicateCommand.Execute().ToTask(token);
        var copied = pages.Tab.PageCount;
        var chosen = tools.SelectedPages.ToArray();
        _ = await tools.DeleteCommand.Execute().ToTask(token);

        await Assert.That(copied).IsEqualTo(StartPages + 1);
        await Assert.That(chosen).IsEquivalentTo([1]);
        await Assert.That(pages.Tab.PageCount).IsEqualTo(StartPages);
        await Assert.That(tools.SelectedPages.Length).IsEqualTo(1);
    }

    /// <summary>The pages of other files go before the chosen page, or at the end.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task AddsThePagesOfOtherFiles(CancellationToken token)
    {
        using var pages = await OpenPages.OpenAsync(TestPdf.Create(StartPages));
        var tools = pages.Tab.Pages;
        var file = Beside(pages, "added.pdf");
        await File.WriteAllBytesAsync(file, TestPdf.Create(AddedPages), token);
        string[] chosen = [];
        _ = tools.InsertInteraction.RegisterHandler(context => context.SetOutput(chosen));
        _ = tools.MergeFilesInteraction.RegisterHandler(context => context.SetOutput(chosen));

        _ = await tools.InsertFilesCommand.Execute().ToTask(token);
        _ = await tools.MergeFilesCommand.Execute().ToTask(token);
        var none = pages.Tab.PageCount;
        chosen = [file];
        tools.SelectPages([1]);
        _ = await tools.InsertFilesCommand.Execute().ToTask(token);
        var inserted = tools.SelectedPages.ToArray();
        _ = await tools.MergeFilesCommand.Execute().ToTask(token);

        await Assert.That(none).IsEqualTo(StartPages);
        await Assert.That(inserted).IsEquivalentTo([1, 1 + 1]);
        await Assert.That(pages.Tab.PageCount).IsEqualTo(StartPages + AddedPages + AddedPages);
    }

    /// <summary>The chosen pages are saved as a file of their own, never over the document they come from.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task SavesThePagesAsAFile(CancellationToken token)
    {
        using var pages = await OpenPages.OpenAsync(TestPdf.Create(StartPages));
        var tools = pages.Tab.Pages;
        tools.SelectPages([0, 1]);
        var destination = default(string);
        _ = tools.ExtractInteraction.RegisterHandler(context => context.SetOutput(destination));

        _ = await tools.ExtractCommand.Execute().ToTask(token);
        var givenUp = pages.Tab.Notice;
        destination = pages.Tab.FilePath;
        _ = await tools.ExtractCommand.Execute().ToTask(token);
        var refused = pages.Tab.Notice;
        destination = Beside(pages, "chosen.pdf");
        _ = await tools.ExtractCommand.Execute().ToTask(token);
        using var made = new HyperPdfEngine().Open(destination, null);

        await Assert.That(givenUp).IsNullOrEmpty();
        await Assert.That(refused).IsEqualTo("Choose a different file so the open document is not replaced.");
        await Assert.That(pages.Tab.Notice).StartsWith("Extracted 2 pages.");
        await Assert.That(made.PageCount).IsEqualTo(AddedPages);
    }

    /// <summary>Every page can be chosen, the page being read is added once, and settling on a page chooses it alone.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task ChoosesPages(CancellationToken token)
    {
        using var pages = await OpenPages.OpenAsync(TestPdf.Create(StartPages));
        var tools = pages.Tab.Pages;
        _ = await tools.SelectAllCommand.Execute().ToTask(token);
        var all = tools.SelectedPages.Length;
        tools.Follow(new(1, "2", 1, 1));
        var kept = tools.SelectedPages.Length;
        tools.SelectPages([1]);
        _ = await tools.AddCurrentToSelectionCommand.Execute().ToTask(token);
        _ = await tools.AddCurrentToSelectionCommand.Execute().ToTask(token);
        var added = tools.SelectedPages.ToArray();
        tools.SelectPages([1]);
        tools.Follow(null);
        tools.Follow(new(0, "1", 1, 1));

        await Assert.That(all).IsEqualTo(StartPages);
        await Assert.That(kept).IsEqualTo(StartPages);
        await Assert.That(added).IsEquivalentTo([0, 1]);
        await Assert.That(tools.SelectedPages).IsEquivalentTo([0]);
    }

    /// <summary>Gets a file beside the open document.</summary>
    /// <param name="pages">The open document.</param>
    /// <param name="name">The file's name.</param>
    /// <returns>The path.</returns>
    private static string Beside(OpenPages pages, string name) => Path.Combine(Path.GetDirectoryName(pages.Tab.FilePath)!, name);
}
