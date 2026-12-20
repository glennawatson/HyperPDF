// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Windows.Input;
using HyperPdf.Core.Annotations;
using HyperPdf.Core.Geometry;
using HyperPdf.ViewModels.Markup;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks filtering and sorting the comment list, and saving what it shows.</summary>
public sealed class CommentFilterTests
{
    /// <summary>The words of the first note.</summary>
    private const string FirstWords = "zebra";

    /// <summary>The words of the second note.</summary>
    private const string SecondWords = "apple";

    /// <summary>The author of the first note.</summary>
    private const string FirstAuthor = "Zoe";

    /// <summary>The author of the other comments.</summary>
    private const string SecondAuthor = "Ana";

    /// <summary>The side of the shape drawn, in points.</summary>
    private const float Side = 60;

    /// <summary>The comments the tests list.</summary>
    private const int Count = 3;

    /// <summary>The choice in the sort list that sorts by author.</summary>
    private const int ByAuthor = 2;

    /// <summary>The choice in the sort list that sorts by type.</summary>
    private const int ByType = 3;

    /// <summary>The choice in the sort list that sorts by colour.</summary>
    private const int ByColour = 4;

    /// <summary>The choice in the review list that shows accepted comments.</summary>
    private const int AcceptedChoice = 2;

    /// <summary>The choice in the type list that shows drawings and shapes.</summary>
    private const int DrawingsChoice = 3;

    /// <summary>Where the comments go.</summary>
    private static readonly PagePoint At = new(100, 200);

    /// <summary>Each filter leaves only the comments that match, and clearing the filter shows every one again.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task EachFilterLeavesWhatMatches()
    {
        using var pages = await OpenPages.TextAsync(1);
        var comments = await AddCommentsAsync(pages);
        _ = comments.SetStatus(comments.Items[0].Annotation, ReviewState.Accepted);

        comments.FilterAuthor = FirstAuthor;
        var byAuthor = comments.VisibleItems.Count;
        Clear(comments);
        comments.FilterType = DrawingsChoice;
        var byType = comments.VisibleItems[0].Annotation.Kind;
        Clear(comments);
        comments.FilterReview = AcceptedChoice;
        var byReview = comments.VisibleItems[0].Annotation.Contents;
        Clear(comments);
        comments.FilterColor = IndexOfColour(comments.Items[1].ColorName);
        var byColour = comments.VisibleItems.All(item => item.ColorName == comments.Items[1].ColorName);
        Clear(comments);
        comments.FilterText = SecondWords;
        _ = await TestWait.UntilAsync(() => comments.VisibleItems.Count == 1);
        var byWords = comments.VisibleItems[0].Annotation.Contents;
        comments.FilterText = "nothing says this";
        var none = await TestWait.UntilAsync(() => comments.NoMatches);
        Clear(comments);
        _ = await TestWait.UntilAsync(() => comments.VisibleItems.Count == Count);

        using (Assert.Multiple())
        {
            await Assert.That(byAuthor).IsEqualTo(1);
            await Assert.That(byType).IsEqualTo(AnnotationKind.Rectangle);
            await Assert.That(byReview).IsEqualTo(FirstWords);
            await Assert.That(byColour).IsTrue();
            await Assert.That(byWords).IsEqualTo(SecondWords);
            await Assert.That(none).IsTrue();
            await Assert.That(comments.NoMatches).IsFalse();
            await Assert.That(comments.FilterText).IsEmpty();
        }
    }

    /// <summary>The list sorts by author, type, colour and date, and equal comments keep the order of the page.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task SortsTheList()
    {
        using var pages = await OpenPages.TextAsync(1);
        var comments = await AddCommentsAsync(pages);

        comments.SortOrder = ByAuthor;
        string[] authors = [.. comments.VisibleItems.Select(static item => item.AuthorName)];
        comments.SortOrder = ByType;
        string[] kinds = [.. comments.VisibleItems.Select(static item => item.KindName)];
        comments.SortOrder = ByColour;
        string[] colours = [.. comments.VisibleItems.Select(static item => item.ColorName)];
        comments.SortOrder = 1;
        DateTimeOffset?[] dates = [.. comments.VisibleItems.Select(static item => item.Annotation.Modified)];
        comments.SortOrder = 0;

        using (Assert.Multiple())
        {
            await Assert.That(authors).IsEquivalentTo([SecondAuthor, SecondAuthor, FirstAuthor]);
            await Assert.That(authors[^1]).IsEqualTo(FirstAuthor);
            await Assert.That(kinds.SequenceEqual(kinds.Order(StringComparer.CurrentCulture))).IsTrue();
            await Assert.That(colours.SequenceEqual(colours.Order(StringComparer.CurrentCultureIgnoreCase))).IsTrue();
            await Assert.That(dates[0] >= dates[^1]).IsTrue();
            await Assert.That(comments.VisibleItems[0].Annotation.Contents).IsEqualTo(FirstWords);
        }
    }

    /// <summary>The filter window is asked for, and so is the review history of the comment picked.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task OpensTheFilterAndTheHistory()
    {
        using var pages = await OpenPages.TextAsync(1);
        var comments = await AddCommentsAsync(pages);
        AnnotationsViewModel? filtered = null;
        AnnotationItemViewModel? history = null;
        using var filter = comments.ShowFilterInteraction.RegisterHandler(context =>
        {
            filtered = context.Input;
            context.SetOutput(RxVoid.Default);
        });
        using var review = comments.ShowReviewHistoryInteraction.RegisterHandler(context =>
        {
            history = context.Input;
            context.SetOutput(RxVoid.Default);
        });
        comments.Select(comments.Items[1].Annotation);

        ((ICommand)comments.ShowFilterCommand).Execute(null);
        ((ICommand)comments.ShowReviewHistoryCommand).Execute(null);

        using (Assert.Multiple())
        {
            await Assert.That(filtered).IsSameReferenceAs(comments);
            await Assert.That(history!.Annotation.Contents).IsEqualTo(SecondWords);
        }
    }

    /// <summary>With no comments, there is nothing to save and the reader is told so; giving up the format saves nothing.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ASummaryNeedsComments()
    {
        using var pages = await OpenPages.TextAsync(1);
        var comments = pages.Tab.Annotations;
        var asked = 0;
        using var format = comments.CommentSummaryFormatInteraction.RegisterHandler(context =>
        {
            asked++;
            context.SetOutput(null);
        });

        _ = await comments.SaveCommentSummaryCommand.Execute().ToTask();
        var empty = asked;
        var notice = pages.Tab.Notice;
        _ = await AddCommentsAsync(pages);
        _ = await comments.SaveCommentSummaryCommand.Execute().ToTask();

        using (Assert.Multiple())
        {
            await Assert.That(empty).IsEqualTo(0);
            await Assert.That(notice).IsNotNull();
            await Assert.That(asked).IsEqualTo(1);
        }
    }

    /// <summary>Adds two notes by different people and a shape, and lists them.</summary>
    /// <param name="pages">The open document.</param>
    /// <returns>The document's comments.</returns>
    private static async Task<AnnotationsViewModel> AddCommentsAsync(OpenPages pages)
    {
        var comments = pages.Tab.Annotations;
        var words = FirstWords;
        using var prompt = comments.PromptInteraction.RegisterHandler(context => context.SetOutput(words));
        comments.Owner.Services.Settings.CommentAuthor = FirstAuthor;
        _ = await comments.AddNote(0, At).ToTask();
        comments.Owner.Services.Settings.CommentAuthor = SecondAuthor;
        words = SecondWords;
        comments.Color = AnnotationColors.Clay;
        _ = await comments.AddNote(0, new(At.X + Side, At.Y)).ToTask();
        _ = comments.AddShape(0, AnnotationKind.Rectangle, At, new(At.X + Side, At.Y + Side));
        comments.RefreshItems();
        return comments;
    }

    /// <summary>Clears every filter, from the menu.</summary>
    /// <param name="comments">The comments.</param>
    private static void Clear(AnnotationsViewModel comments) => ((ICommand)comments.ClearFilterCommand).Execute(null);

    /// <summary>Finds a colour in the choices of the colour filter.</summary>
    /// <param name="name">The colour's name.</param>
    /// <returns>Its place.</returns>
    private static int IndexOfColour(string name)
    {
        for (var i = 0; i < AnnotationsViewModel.ColorFilterOptions.Count; i++)
        {
            if (AnnotationsViewModel.ColorFilterOptions[i] == name)
            {
                return i;
            }
        }

        return 0;
    }
}
