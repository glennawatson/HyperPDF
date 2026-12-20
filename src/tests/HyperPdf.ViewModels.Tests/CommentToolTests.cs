// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Windows.Input;
using HyperPdf.Core.Annotations;
using HyperPdf.Core.Geometry;
using HyperPdf.ViewModels.Markup;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks the comment tools: choosing one, what each adds to the page, and changing or removing it.</summary>
public sealed class CommentToolTests
{
    /// <summary>The words typed at the prompts.</summary>
    private const string Words = "Look here";

    /// <summary>The words of a stamp of the reader's own.</summary>
    private const string OwnStamp = "SEEN";

    /// <summary>What a measurement says.</summary>
    private const string Measurement = "Area 12 m²";

    /// <summary>The side of the shapes drawn, in points.</summary>
    private const float Side = 60;

    /// <summary>The bytes of each pixel of a picture.</summary>
    private const int Channels = 4;

    /// <summary>The width and height of the pictures, in pixels.</summary>
    private const int PictureSide = 2;

    /// <summary>Two comments, such as a measurement's lines and its label.</summary>
    private const int Two = 2;

    /// <summary>Where the tests draw.</summary>
    private static readonly PagePoint At = new(100, 200);

    /// <summary>The other end of what the tests draw.</summary>
    private static readonly PagePoint To = new(At.X + Side, At.Y + Side);

    /// <summary>Only the tools that mark text make a text mark.</summary>
    /// <param name="tool">The tool.</param>
    /// <param name="kind">The mark it makes, or <see langword="null"/>.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(AnnotationTool.Highlight, AnnotationKind.Highlight)]
    [Arguments(AnnotationTool.Underline, AnnotationKind.Underline)]
    [Arguments(AnnotationTool.StrikeOut, AnnotationKind.StrikeOut)]
    [Arguments(AnnotationTool.RedactText, AnnotationKind.Redaction)]
    [Arguments(AnnotationTool.Note, null)]
    public async Task OnlyTextToolsMarkText(AnnotationTool tool, AnnotationKind? kind) =>
        await Assert.That(AnnotationToolKinds.GetMarkupKind(tool)).IsEqualTo(kind);

    /// <summary>A stamp has the words chosen, and the reader's own words when they type some.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task StampsWithTheWordsChosen()
    {
        using var pages = await OpenPages.TextAsync(1);
        var comments = pages.Tab.Annotations;
        using var prompt = comments.PromptInteraction.RegisterHandler(static context => context.SetOutput($" {OwnStamp} "));
        var idle = comments.StampButtonLabel;

        ((ICommand)comments.SetStampCommand).Execute("APPROVED");
        var first = comments.AddStamp(0, At);
        ((ICommand)comments.CustomStampCommand).Execute(null);
        var second = comments.AddStamp(0, To);
        ((ICommand)comments.SetStampCommand).Execute(null);
        var made = pages.CommentsOn(0);

        using (Assert.Multiple())
        {
            await Assert.That(idle).IsEqualTo("Stamp");
            await Assert.That(first).IsTrue();
            await Assert.That(second).IsTrue();
            await Assert.That(made.Count).IsEqualTo(Two);
            await Assert.That(made.TrueForAll(static mark => mark.Kind == AnnotationKind.Stamp)).IsTrue();
            await Assert.That(comments.StampButtonLabel).Contains(OwnStamp);
        }
    }

    /// <summary>A chosen picture is stamped in its own shape, and a file that is no picture is told to the reader.</summary>
    /// <param name="readable">Whether the file is a picture.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task StampsAPicture(bool readable)
    {
        using var pages = await OpenPages.TextAsync(1);
        var comments = pages.Tab.Annotations;
        ((FakeRenderHead)comments.Owner.Services.Head).Image = readable ? new("seal.png", new byte[PictureSide * PictureSide * Two * Channels], PictureSide * Two, PictureSide) : null;
        using var choose = comments.ChoosePictureInteraction.RegisterHandler(static context => context.SetOutput("seal.png"));

        _ = await comments.PictureStampCommand.Execute().ToTask();
        _ = readable && comments.AddStamp(0, At);
        var made = pages.CommentsOn(0);

        using (Assert.Multiple())
        {
            await Assert.That(pages.Tab.Notice is null).IsEqualTo(readable);
            await Assert.That(comments.Tool).IsEqualTo(readable ? AnnotationTool.Stamp : AnnotationTool.Select);
            await Assert.That(made.Count).IsEqualTo(readable ? 1 : 0);
            await Assert.That(made.TrueForAll(static mark => mark.Bounds.Width > mark.Bounds.Height)).IsTrue();
        }
    }

    /// <summary>A measurement kept on the page is its lines and its words, and one undo takes both away.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task KeepsAMeasurement()
    {
        using var pages = await OpenPages.TextAsync(1);
        var comments = pages.Tab.Annotations;

        var tooShort = comments.AddMeasurement(0, [At], false, Measurement);
        var added = comments.AddMeasurement(0, [At, To, new(At.X, To.Y)], true, Measurement);
        var made = pages.CommentsOn(0);
        ((ICommand)comments.UndoCommand).Execute(null);
        var undone = pages.CommentsOn(0).Count;
        var canRedo = comments.CanRedo;
        ((ICommand)comments.RedoCommand).Execute(null);

        using (Assert.Multiple())
        {
            await Assert.That(tooShort).IsFalse();
            await Assert.That(added).IsTrue();
            await Assert.That(made.Count).IsEqualTo(Two);
            await Assert.That(made[0].Contents).IsEqualTo(Measurement);
            await Assert.That(undone).IsEqualTo(0);
            await Assert.That(canRedo).IsTrue();
            await Assert.That(pages.CommentsOn(0).Count).IsEqualTo(Two);
        }
    }

    /// <summary>Words typed at the prompt become a callout where the page was dragged; giving up adds nothing.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task AddsACalloutWithTheWordsTyped()
    {
        using var pages = await OpenPages.TextAsync(1);
        var comments = pages.Tab.Annotations;
        string? typed = null;
        using var prompt = comments.PromptInteraction.RegisterHandler(context => context.SetOutput(typed));

        _ = await comments.AddCallout(0, At, To).ToTask();
        var givenUp = pages.CommentsOn(0).Count;
        typed = Words;
        _ = await comments.AddCallout(0, At, To).ToTask();
        var made = pages.CommentsOn(0);

        using (Assert.Multiple())
        {
            await Assert.That(givenUp).IsEqualTo(0);
            await Assert.That(made.Count).IsEqualTo(1);
            await Assert.That(made[0].Kind).IsEqualTo(AnnotationKind.Callout);
            await Assert.That(made[0].Contents).IsEqualTo(Words);
        }
    }

    /// <summary>A typed, a drawn and a picture signature are each placed and picked; a mark with nothing in it is not.</summary>
    /// <param name="style">How the signature is made.</param>
    /// <param name="empty">Whether there is nothing in it.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(SignatureMarkStyle.Typed, false)]
    [Arguments(SignatureMarkStyle.Drawn, false)]
    [Arguments(SignatureMarkStyle.Image, false)]
    [Arguments(SignatureMarkStyle.Typed, true)]
    public async Task PlacesASignature(SignatureMarkStyle style, bool empty)
    {
        using var pages = await OpenPages.TextAsync(1);
        var comments = pages.Tab.Annotations;
        var pixels = new byte[PictureSide * PictureSide * Channels];
        pixels.AsSpan().Fill(byte.MaxValue);
        var mark = style switch
        {
            SignatureMarkStyle.Typed => SignatureMark.Typed(SignatureMarkKind.Signature, "Sam Lee")!,
            SignatureMarkStyle.Drawn => SignatureMark.Drawn(SignatureMarkKind.Signature, [At, To, new(To.X + Side, At.Y)], [Two + 1])!,
            _ => new() { Style = style, Width = PictureSide, Height = PictureSide, Pixels = pixels },
        };

        var placed = comments.PlaceMark(0, new(At.X, At.Y, Side * Two, Side), empty ? new() : mark);

        using (Assert.Multiple())
        {
            await Assert.That(placed is null).IsEqualTo(empty);
            await Assert.That(comments.Selected).IsEqualTo(placed);
            await Assert.That(pages.CommentsOn(0).Count).IsEqualTo(empty ? 0 : 1);
            await Assert.That(placed?.Kind ?? AnnotationKind.Signature).IsEqualTo(AnnotationKind.Signature);
        }
    }

    /// <summary>The selected lines are marked on every page they cover, and one undo takes the marks away.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task MarksTheSelectionOnEveryPage()
    {
        using var pages = await OpenPages.TextAsync(Two);
        var comments = pages.Tab.Annotations;
        var lines = new Dictionary<int, List<PageRect>> { [0] = [pages.WordOn(0)], [1] = [pages.WordOn(1)], [Two] = [] };

        ((ICommand)comments.MarkSelectionCommand).Execute(new MarkSelectionRequest(AnnotationKind.Highlight, AnnotationColors.Sage, lines));
        var first = pages.CommentsOn(0);
        var second = pages.CommentsOn(1);
        ((ICommand)comments.UndoCommand).Execute(null);

        using (Assert.Multiple())
        {
            await Assert.That(first.Count).IsEqualTo(1);
            await Assert.That(first[0].Color).IsEqualTo(AnnotationColors.Sage);
            await Assert.That(second.Count).IsEqualTo(1);
            await Assert.That(pages.CommentsOn(0)).IsEmpty();
            await Assert.That(pages.CommentsOn(1)).IsEmpty();
        }
    }

    /// <summary>The selected text becomes a link to the address typed, and nothing when no address is typed.</summary>
    /// <param name="typed">What is typed.</param>
    /// <param name="made">Whether there is then a change to undo.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(" https://example.com ", true)]
    [Arguments("", false)]
    [Arguments("not an address", false)]
    public async Task LinksTheSelection(string typed, bool made)
    {
        using var pages = await OpenPages.TextAsync(1);
        var comments = pages.Tab.Annotations;
        var asked = 0;
        using var prompt = comments.PromptInteraction.RegisterHandler(context =>
        {
            asked++;
            context.SetOutput(typed);
        });

        ((ICommand)comments.LinkSelectionCommand).Execute(new Dictionary<int, List<PageRect>>());
        ((ICommand)comments.LinkSelectionCommand).Execute(new Dictionary<int, List<PageRect>> { [0] = [pages.WordOn(0)] });

        using (Assert.Multiple())
        {
            await Assert.That(asked).IsEqualTo(1);
            await Assert.That(comments.CanUndo).IsEqualTo(made);
        }
    }

    /// <summary>The colour, line and size menus change what is picked as well as what is drawn next.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task MenusChangeThePickedComment()
    {
        using var pages = await OpenPages.TextAsync(1);
        var comments = pages.Tab.Annotations;
        _ = comments.AddShape(0, AnnotationKind.Rectangle, At, To);
        comments.Select(pages.CommentsOn(0)[0]);

        ((ICommand)comments.SetColorCommand).Execute("Green");
        ((ICommand)comments.SetLineWidthCommand).Execute("Thick");
        var shape = comments.Selected!;
        var again = comments.Restyle(shape, shape.LineWidth);
        _ = comments.AddInk(0, [At, To], [Two], AnnotationKind.FreehandHighlight);
        _ = comments.AddInk(0, [At, To], [Two], AnnotationKind.Signature);
        _ = comments.AddCaret(0, At);
        comments.Deselect();
        ((ICommand)comments.SetLineWidthCommand).Execute("Thin");
        var made = pages.CommentsOn(0);

        using (Assert.Multiple())
        {
            await Assert.That(shape.Color).IsEqualTo(AnnotationColors.Deep(comments.Color));
            await Assert.That(shape.LineWidth).IsEqualTo(AnnotationsViewModel.LineWidths[^1].Value);
            await Assert.That(again).IsFalse();
            await Assert.That(made[1].Color).IsEqualTo(comments.Color);
            await Assert.That(made[Two].Color).IsEqualTo(AnnotationColors.Ink);
            await Assert.That(made[^1].Kind).IsEqualTo(AnnotationKind.Caret);
            await Assert.That(comments.Selected).IsNull();
        }
    }

    /// <summary>The menus of one comment recolour it, set its status, go to it, and delete it.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ACommentsOwnMenuChangesIt()
    {
        using var pages = await OpenPages.TextAsync(Two);
        var comments = pages.Tab.Annotations;
        using var prompt = comments.PromptInteraction.RegisterHandler(static context => context.SetOutput(Words));
        _ = await comments.AddNote(1, At).ToTask();
        comments.RefreshItems();

        ((ICommand)comments.RecolorAnnotationCommand).Execute(new AnnotationColorChoice(comments.Items[0].Annotation, AnnotationColors.Clay));
        ((ICommand)comments.SetAnnotationStatusCommand).Execute(new AnnotationStatusChoice(comments.Items[0].Annotation, ReviewState.Accepted));
        var item = comments.Items[0];
        comments.Select(null);
        ((ICommand)comments.GoToCommand).Execute(null);
        var nowhere = comments.Selected;
        ((ICommand)comments.GoToCommand).Execute(item);
        var picked = comments.Selected;
        _ = await TestWait.UntilAsync(() => pages.Tab.CurrentPageIndex == 1);
        ((ICommand)comments.OpenBubbleForCommand).Execute(null);
        var open = comments.HasBubble;
        ((ICommand)comments.DeleteCommand).Execute(item);

        using (Assert.Multiple())
        {
            await Assert.That(item.Annotation.Color).IsEqualTo(AnnotationColors.Clay);
            await Assert.That(item.Status).IsEqualTo(ReviewState.Accepted);
            await Assert.That(nowhere).IsNull();
            await Assert.That(picked).IsEqualTo(item.Annotation);
            await Assert.That(open).IsTrue();
            await Assert.That(comments.HasBubble).IsFalse();
            await Assert.That(comments.Selected).IsNull();
            await Assert.That(comments.Items).IsEmpty();
        }
    }

    /// <summary>With nothing picked, the comment menus change nothing and ask nothing.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task MenusNeedAComment()
    {
        using var pages = await OpenPages.TextAsync(1);
        var comments = pages.Tab.Annotations;
        var asked = 0;
        using var prompt = comments.PromptInteraction.RegisterHandler(context =>
        {
            asked++;
            context.SetOutput(Words);
        });
        ICommand[] commands =
        [
            comments.DeleteCommand, comments.ReplyCommand, comments.OpenBubbleForCommand,
            comments.ReplyInBubbleForCommand, comments.UndoCommand, comments.RedoCommand, comments.ShowReviewHistoryCommand,
        ];

        foreach (var command in commands)
        {
            command.Execute(null);
        }

        using (Assert.Multiple())
        {
            await Assert.That(asked).IsEqualTo(0);
            await Assert.That(comments.HasBubble).IsFalse();
            await Assert.That(comments.CanUndo).IsFalse();
            await Assert.That(pages.CommentsOn(0)).IsEmpty();
        }
    }
}
