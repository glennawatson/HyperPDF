// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.TestAssets;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks local file and page workflows with a real PDF engine.</summary>
public sealed class OfflineReviewToolsTests
{
    /// <summary>A word in the test documents.</summary>
    private const string SearchWord = "quick";

    /// <summary>Checks the numbered reading order points to editable PDF tag ids.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task ReadingRegionsPointToExistingTags(CancellationToken token)
    {
        using var test = new TestServices();
        var path = test.CreateDocument("tagged.pdf", TestPdf.CreateTagged());
        using var document = await test.Services.Engine.Load(path, null).ToTask(token);
        var editor = DocumentFeature<ITagEditor>.Get(document)!;
        var regions = await editor.ReadRegions(0).ToTask(token);
        var tags = editor.GetTags();

        await Assert.That(regions).IsNotEmpty();
        await Assert.That(Array.TrueForAll(regions, region => tags.Exists(tag => tag.Id == region.TagId))).IsTrue();
    }

    /// <summary>Shows an explanation when reading order is opened on a page without editable tags.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task OpeningReadingOrderOnUntaggedPageShowsNotice(CancellationToken token)
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("untagged.pdf", 1)]);
        var tab = main.SelectedTab!;

        _ = await tab.Tags.ToggleReadingOrderCommand.Execute().ToTask(token);

        await Assert.That(await TestWait.UntilAsync(() => tab.Notice == "There are no editable tagged regions on this page.").WaitAsync(token)).IsTrue();
        await Assert.That(tab.Tags.ReadingOrderPage).IsNull();
    }

    /// <summary>Marks one search hit while preserving the underlying page text until Apply Redactions.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task SearchRedactionsMarkOnlyTheChosenHit(CancellationToken token)
    {
        const int Pages = 2;
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("search.pdf", Pages)]);
        var tab = main.SelectedTab!;
        var search = tab.Search;
        search.Open();
        search.Query = SearchWord;
        _ = await TestWait.UntilAsync(() => search.Results.Count >= Pages && !search.IsSearching);
        using var review = search.RedactionMatchesInteraction.RegisterHandler(static context =>
        {
            context.Input.SetSelected(0, true);
            context.SetOutput(true);
        });

        _ = await search.MarkSearchMatchesCommand.Execute().ToTask(token);
        var document = tab.TryGetDocument()!;
        var editor = DocumentFeature<IAnnotationEditor>.Get(document)!;
        var marks = new List<PageAnnotation>();
        editor.GetAnnotations(0, marks);
        editor.GetAnnotations(1, marks);

        await Assert.That(marks.Count(static mark => mark.Kind == AnnotationKind.Redaction)).IsEqualTo(1);
        await Assert.That(document.GetText(0, 0, document.GetCharacterCount(0))).Contains(SearchWord);
    }
}
