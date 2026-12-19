// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.TestAssets;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Tests <see cref="OutlineEditViewModel"/>: changing the bookmarks from the side panel.</summary>
public sealed class OutlineEditViewModelTests
{
    /// <summary>The first bookmark of the sample.</summary>
    private const string First = "Red";

    /// <summary>The second bookmark of the sample.</summary>
    private const string Second = "Plain";

    /// <summary>The words typed for a bookmark.</summary>
    private const string Typed = "Appendix";

    /// <summary>A bookmark is added with the words typed, renamed, and removed again.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task AddsRenamesAndRemoves(CancellationToken token)
    {
        using var pages = await OpenPages.OpenAsync(OpenHintSamples.CreateStyledOutline());
        var tab = pages.Tab;
        var editing = tab.OutlineEditing;
        var words = Typed;
        using var prompt = editing.PromptInteraction.RegisterHandler(context => context.SetOutput(words));

        _ = await editing.AddCommand.Execute().ToTask(token);
        var added = Titles(tab);
        tab.SelectedOutlineItem = tab.Outline[1];
        words = "Summary";
        _ = await editing.RenameCommand.Execute().ToTask(token);
        var renamed = Titles(tab);
        tab.SelectedOutlineItem = tab.Outline[0];
        _ = await editing.RemoveCommand.Execute().ToTask(token);

        await Assert.That(added).Contains(Typed);
        await Assert.That(renamed).Contains("Summary");
        await Assert.That(renamed).DoesNotContain(Second);
        await Assert.That(Titles(tab)).DoesNotContain(First);
        await Assert.That(editing.Status).IsNotEmpty();
        await Assert.That(tab.HasUnsavedChanges).IsTrue();
    }

    /// <summary>Bookmarks move up and down, and in and out of the one above; an open bookmark stays open.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task MovesTheChosenBookmark(CancellationToken token)
    {
        using var pages = await OpenPages.OpenAsync(OpenHintSamples.CreateStyledOutline());
        var tab = pages.Tab;
        var editing = tab.OutlineEditing;

        tab.SelectedOutlineItem = tab.Outline[1];
        _ = await editing.MoveUpCommand.Execute().ToTask(token);
        var up = Titles(tab);
        var selected = tab.SelectedOutlineItem?.Title;
        _ = await editing.MoveDownCommand.Execute().ToTask(token);
        var down = Titles(tab);
        _ = await editing.IndentCommand.Execute().ToTask(token);
        var inside = tab.Outline.Single().Children.Single().Title;
        tab.Outline[0].IsExpanded = true;
        _ = await editing.OutdentCommand.Execute().ToTask(token);

        await Assert.That(up).IsEqualTo($"{Second},{First}");
        await Assert.That(selected).IsEqualTo(Second);
        await Assert.That(down).IsEqualTo($"{First},{Second}");
        await Assert.That(inside).IsEqualTo(Second);
        await Assert.That(Titles(tab)).IsEqualTo($"{First},{Second}");
        await Assert.That(tab.Outline[0].IsExpanded).IsTrue();
    }

    /// <summary>The buttons that cannot do anything are off, and giving up the words adds nothing.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task SaysWhatCanBeDone(CancellationToken token)
    {
        using var pages = await OpenPages.OpenAsync(OpenHintSamples.CreateStyledOutline());
        var tab = pages.Tab;
        var editing = tab.OutlineEditing;
        using var prompt = editing.PromptInteraction.RegisterHandler(static context => context.SetOutput(null));

        tab.SelectedOutlineItem = tab.Outline[0];
        _ = await editing.AddCommand.Execute().ToTask(token);

        await Assert.That(Titles(tab)).IsEqualTo($"{First},{Second}");
        await Assert.That(editing.CanMoveUp).IsFalse();
        await Assert.That(editing.CanMoveDown).IsTrue();
        await Assert.That(editing.CanIndent).IsFalse();
        await Assert.That(editing.CanOutdent).IsFalse();
        await Assert.That(OutlineItems.Find(tab.Outline, 0)).IsNull();
    }

    /// <summary>Gets the titles of the top bookmarks, joined with commas.</summary>
    /// <param name="tab">The tab.</param>
    /// <returns>The titles.</returns>
    private static string Titles(DocumentTabViewModel tab) => string.Join(',', tab.Outline.Select(static item => item.Title));
}
