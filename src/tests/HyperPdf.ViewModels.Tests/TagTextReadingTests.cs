// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.TestAssets;
using HyperPdf.ViewModels.Sidebar;
using HyperPdf.ViewModels.Viewing;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks the tags tree says what each tag holds, so one link or paragraph can be told from the next.</summary>
public sealed class TagTextReadingTests
{
    /// <summary>The type of a list item's text.</summary>
    private const string ItemText = "LBody";

    /// <summary>The longest wait for the texts.</summary>
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    /// <summary>Verifies the rows give their page first, then their own text once the panel shows, and keep what the reader closed and chose.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task OpenPanel_NamesEachTagByItsText(CancellationToken cancellationToken)
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("tag-texts.pdf", StructuredTestPdf.CreateTagged())]);
        var tab = main.SelectedTab!;
        var tags = tab.Tags;
        var before = Find(tags, "H1").Row;
        Find(tags, "Table").IsExpanded = false;
        tags.SelectedItem = Find(tags, ItemText);

        tab.SidebarMode = SidebarMode.Tags;
        tab.SidebarVisible = true;
        await Assert.That(() => Find(tags, "H1").Row).WaitsFor(static row => row.IsEqualTo("Heading 1: Report"), Limit, cancellationToken: cancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(before).IsEqualTo("Heading 1, page 1");
            await Assert.That(Find(tags, "TH").Row).IsEqualTo("Table header cell: Item");
            await Assert.That(Find(tags, ItemText).Row).IsEqualTo("List item text: Open the box");
            await Assert.That(Find(tags, ItemText).SpokenName).Contains("Open the box");
            await Assert.That(Find(tags, "Table").IsExpanded).IsFalse();
            await Assert.That(Find(tags, "L").IsExpanded).IsTrue();
            await Assert.That(tags.SelectedItem).IsSameReferenceAs(Find(tags, ItemText));
        }
    }

    /// <summary>Verifies each tag has the tags inside it under it, in reading order.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Roots_HoldTheTagsInsideThem()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("tag-tree.pdf", StructuredTestPdf.CreateTagged())]);
        var tags = main.SelectedTab!.Tags;

        var root = await Assert.That(tags.Roots).HasSingleItem();

        await Assert.That(string.Join(' ', root!.Children.Select(static item => item.Tag.Type))).IsEqualTo("H1 Table L");
        await Assert.That(string.Join(' ', root.Children[1].Children.Select(static item => item.Tag.Type))).IsEqualTo("TR TR");
        await Assert.That(root.Children[0].Children).IsEmpty();
    }

    /// <summary>Verifies a tag on several pages keeps the text it starts with, a changed text replaces the old one, and nothing new changes nothing.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Keep_TakesTheStartOfEachTag()
    {
        var cache = new TagTextCache();
        var first = TagTextReading.Keep(cache, new([0, 1], [new(1, "start"), new(1, "rest"), new(1 + 1, "other")]));
        var same = TagTextReading.Keep(cache, new([0], [new(1, "start")]));
        var changed = TagTextReading.Keep(cache, new([0], [new(1, "edited")]));
        var nothing = TagTextReading.Keep(cache, TagTextsFound.None);

        await Assert.That(first).IsTrue();
        await Assert.That(same).IsFalse();
        await Assert.That(changed).IsTrue();
        await Assert.That(nothing).IsFalse();
        await Assert.That(cache.Texts[1]).IsEqualTo("edited");
        await Assert.That(cache.PagesRead).IsEquivalentTo([0, 1]);
    }

    /// <summary>Finds the first tag of a type.</summary>
    /// <param name="tags">The tags.</param>
    /// <param name="type">The type as the file spells it.</param>
    /// <returns>The row.</returns>
    private static TagItemViewModel Find(TagsViewModel tags, string type) => Array.Find(tags.Items, item => item.Tag.Type == type)!;
}
