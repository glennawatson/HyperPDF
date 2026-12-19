// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Windows.Input;
using HyperPdf.Core.Annotations;
using HyperPdf.Core.Geometry;
using HyperPdf.ViewModels.Markup;
using HyperPdf.ViewModels.Viewing;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks the bubble beside a comment, where its note is read, changed and replied to.</summary>
public sealed class CommentBubbleTests
{
    /// <summary>The words of the note.</summary>
    private const string Words = "Is this right?";

    /// <summary>The words the note is changed to.</summary>
    private const string OtherWords = "Is this still right?";

    /// <summary>The words of the reply.</summary>
    private const string ReplyWords = "Yes";

    /// <summary>The side of the shape drawn, in points.</summary>
    private const float Side = 60;

    /// <summary>Where the note goes.</summary>
    private static readonly PagePoint At = new(100, 200);

    /// <summary>A note typed in a new bubble is added where the page was clicked and picked.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ANewBubbleAddsANote()
    {
        using var pages = await OpenPages.TextAsync(1);
        var comments = pages.Tab.Annotations;

        ((ICommand)comments.BeginNoteBubbleHereCommand).Execute(new PageLocation(0, At));
        var existing = comments.IsExistingBubble;
        var offersReply = comments.CanReplyInBubble;
        comments.BubbleNoteText = $" {Words} ";
        var saved = comments.SaveBubble();
        var made = pages.CommentsOn(0);

        using (Assert.Multiple())
        {
            await Assert.That(existing).IsFalse();
            await Assert.That(offersReply).IsFalse();
            await Assert.That(saved).IsTrue();
            await Assert.That(comments.HasBubble).IsFalse();
            await Assert.That(made.Count).IsEqualTo(1);
            await Assert.That(made[0].Contents).IsEqualTo(Words);
            await Assert.That(comments.Selected).IsEqualTo(made[0]);
            await Assert.That(comments.IsOverCommentTrigger(0, OpenPages.MiddleOf(made[0].Bounds))).IsTrue();
            await Assert.That(comments.IsOverCommentTrigger(0, default)).IsFalse();
        }
    }

    /// <summary>A blank note, a bubble that is closed, and no bubble at all add nothing.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task NothingTypedAddsNothing()
    {
        using var pages = await OpenPages.TextAsync(1);
        var comments = pages.Tab.Annotations;

        var none = comments.SaveBubble();
        var pastTheEnd = comments.BeginNoteBubble(1, At);
        _ = comments.BeginNoteBubble(0, At);
        comments.BubbleNoteText = " ";
        var blank = comments.SaveBubble();
        _ = comments.BeginNoteBubble(0, At);
        comments.BubbleNoteText = Words;
        ((ICommand)comments.CloseBubbleCommand).Execute(null);

        using (Assert.Multiple())
        {
            await Assert.That(none).IsFalse();
            await Assert.That(pastTheEnd).IsFalse();
            await Assert.That(blank).IsFalse();
            await Assert.That(comments.BubbleNoteText).IsEmpty();
            await Assert.That(pages.CommentsOn(0)).IsEmpty();
        }
    }

    /// <summary>The bubble of a note changes its words and takes a reply, which it then shows.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ABubbleChangesTheNoteAndTakesAReply()
    {
        using var pages = await OpenPages.TextAsync(1);
        var comments = AddNote(pages);

        var opened = comments.OpenBubble(comments.Selected);
        var before = comments.BubbleNoteText;
        comments.BubbleNoteText = OtherWords;
        ((ICommand)comments.StartBubbleReplyCommand).Execute(null);
        var replying = comments.IsReplyingInBubble;
        var offers = comments.CanReplyInBubble;
        var blank = comments.SendBubbleReply();
        comments.BubbleReplyText = ReplyWords;
        var sent = comments.SaveBubble();
        var shows = comments.ShowBubbleReplies;
        var replies = comments.ActiveBubble!.RepliesText;
        var saved = comments.SaveBubble();

        using (Assert.Multiple())
        {
            await Assert.That(opened).IsTrue();
            await Assert.That(before).IsEqualTo(Words);
            await Assert.That(replying).IsTrue();
            await Assert.That(offers).IsFalse();
            await Assert.That(blank).IsFalse();
            await Assert.That(sent).IsTrue();
            await Assert.That(shows).IsTrue();
            await Assert.That(replies).Contains(ReplyWords);
            await Assert.That(saved).IsTrue();
            await Assert.That(comments.HasBubble).IsFalse();
            await Assert.That(pages.CommentsOn(0)[0].Contents).IsEqualTo(OtherWords);
        }
    }

    /// <summary>A bubble follows its comment when it changes, and closes when it is undone or deleted.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ABubbleFollowsItsComment()
    {
        using var pages = await OpenPages.TextAsync(1);
        var comments = AddNote(pages);
        ((ICommand)comments.ReplyInBubbleForCommand).Execute(null);
        var replying = comments.IsReplyingInBubble;

        comments.Recolor(comments.Selected!, AnnotationColors.Clay);
        var colour = comments.ActiveBubble!.Color;
        ((ICommand)comments.DeleteBubbleAnnotationCommand).Execute(null);
        var closed = comments.HasBubble;
        var left = pages.CommentsOn(0).Count;
        ((ICommand)comments.DeleteBubbleAnnotationCommand).Execute(null);
        ((ICommand)comments.UndoCommand).Execute(null);
        _ = comments.OpenBubble(pages.CommentsOn(0)[0]);
        ((ICommand)comments.UndoCommand).Execute(null);
        ((ICommand)comments.UndoCommand).Execute(null);

        using (Assert.Multiple())
        {
            await Assert.That(replying).IsTrue();
            await Assert.That(colour).IsEqualTo(AnnotationColors.Clay);
            await Assert.That(closed).IsFalse();
            await Assert.That(left).IsEqualTo(0);
            await Assert.That(pages.CommentsOn(0)).IsEmpty();
            await Assert.That(comments.HasBubble).IsFalse();
        }
    }

    /// <summary>A shape with a note shows a badge at its corner that the pointer finds, and a text box opens no bubble.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task AShapeWithANoteShowsABadge()
    {
        using var pages = await OpenPages.TextAsync(1);
        var comments = pages.Tab.Annotations;
        _ = comments.AddShape(0, AnnotationKind.Rectangle, At, new(At.X + Side, At.Y + Side));
        var shape = pages.CommentsOn(0)[0];
        var bare = comments.HitTestCommentBadge(0, new(shape.Bounds.Right, shape.Bounds.Top));
        _ = comments.OpenBubble(shape);
        comments.BubbleNoteText = Words;
        _ = comments.SaveBubble();
        _ = comments.BeginText(0, At, 0);
        comments.EditingText = Words;
        _ = comments.CommitText();

        var found = comments.HitTestCommentBadge(0, new(shape.Bounds.Right, shape.Bounds.Top));

        using (Assert.Multiple())
        {
            await Assert.That(bare).IsNull();
            await Assert.That(found?.Contents).IsEqualTo(Words);
            await Assert.That(comments.IsOverCommentTrigger(0, new(shape.Bounds.Right, shape.Bounds.Top))).IsTrue();
            await Assert.That(comments.OpenBubble(comments.Selected)).IsFalse();
            await Assert.That(comments.OpenBubble(null)).IsFalse();
        }
    }

    /// <summary>Adds a note and leaves it picked.</summary>
    /// <param name="pages">The open document.</param>
    /// <returns>The document's comments.</returns>
    private static AnnotationsViewModel AddNote(OpenPages pages)
    {
        var comments = pages.Tab.Annotations;
        _ = comments.BeginNoteBubble(0, At);
        comments.BubbleNoteText = Words;
        _ = comments.SaveBubble();
        return comments;
    }
}
