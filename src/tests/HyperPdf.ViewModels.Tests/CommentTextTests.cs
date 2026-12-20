// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Windows.Input;
using HyperPdf.Core.Annotations;
using HyperPdf.Core.Geometry;
using HyperPdf.Core.Text;
using HyperPdf.ViewModels.Markup;
using HyperPdf.ViewModels.Viewing;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks typing text boxes on the pages, and changing their words, format, width and place.</summary>
public sealed class CommentTextTests
{
    /// <summary>The words first typed.</summary>
    private const string Words = "Some words to wrap over lines";

    /// <summary>The words typed later.</summary>
    private const string OtherWords = "Other words";

    /// <summary>The name of the widest line spacing.</summary>
    private const string DoubleName = "Double";

    /// <summary>The width a text box is wrapped at, in points.</summary>
    private const float WrapWidth = 80;

    /// <summary>How far a width may be from the one asked for, in points.</summary>
    private const float Tolerance = 1;

    /// <summary>Where the text goes.</summary>
    private static readonly PagePoint TextAt = new(100, 200);

    /// <summary>Text typed on the page becomes a text box that is picked, and one undo takes it away.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task TypedTextBecomesATextBox()
    {
        using var pages = await OpenPages.TextAsync(1);
        var comments = pages.Tab.Annotations;

        ((ICommand)comments.TypeTextHereCommand).Execute(new PageLocation(0, TextAt));
        var typing = comments.IsEditingText;
        comments.EditingText = Words;
        ((ICommand)comments.FinishTextCommand).Execute(null);
        var made = pages.CommentsOn(0);
        ((ICommand)comments.UndoCommand).Execute(null);

        using (Assert.Multiple())
        {
            await Assert.That(typing).IsTrue();
            await Assert.That(comments.IsEditingText).IsFalse();
            await Assert.That(made.Count).IsEqualTo(1);
            await Assert.That(made[0].Kind).IsEqualTo(AnnotationKind.TextBox);
            await Assert.That(made[0].Contents).IsEqualTo(Words);
            await Assert.That(pages.CommentsOn(0)).IsEmpty();
            await Assert.That(comments.Selected).IsNull();
        }
    }

    /// <summary>Blank text, and text that is dropped, add nothing.</summary>
    /// <param name="words">The words typed.</param>
    /// <param name="drop">Whether they are dropped rather than kept.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments("  ", false)]
    [Arguments(Words, true)]
    public async Task BlankOrDroppedTextAddsNothing(string words, bool drop)
    {
        using var pages = await OpenPages.TextAsync(1);
        var comments = pages.Tab.Annotations;
        var began = comments.BeginTextAt(0, TextAt, WrapWidth);
        comments.EditingText = words;

        ((ICommand)(drop ? comments.DropTextCommand : comments.FinishTextCommand)).Execute(null);

        using (Assert.Multiple())
        {
            await Assert.That(began).IsTrue();
            await Assert.That(comments.IsEditingText).IsFalse();
            await Assert.That(comments.EditingText).IsEmpty();
            await Assert.That(pages.CommentsOn(0)).IsEmpty();
        }
    }

    /// <summary>A text box is edited where it is: the same words write nothing, new words replace it, and blank words remove it.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task EditsATextBoxInPlace()
    {
        using var pages = await OpenPages.TextAsync(1);
        var comments = AddTextBox(pages, 0);
        var version = comments.LastPageChange;

        ((ICommand)comments.EditSelectedTextCommand).Execute(null);
        var filled = comments.EditingText;
        var unchanged = comments.CommitText();
        var same = comments.LastPageChange;
        _ = comments.EditText(comments.Selected);
        comments.EditingText = OtherWords;
        var changed = comments.CommitText();
        var replaced = pages.CommentsOn(0);
        _ = comments.EditText(comments.Selected);
        comments.EditingText = string.Empty;
        var removed = comments.CommitText();

        using (Assert.Multiple())
        {
            await Assert.That(filled).IsEqualTo(Words);
            await Assert.That(unchanged).IsFalse();
            await Assert.That(same).IsEqualTo(version);
            await Assert.That(changed).IsTrue();
            await Assert.That(replaced.Count).IsEqualTo(1);
            await Assert.That(replaced[0].Contents).IsEqualTo(OtherWords);
            await Assert.That(removed).IsTrue();
            await Assert.That(pages.CommentsOn(0)).IsEmpty();
        }
    }

    /// <summary>Only a text box can be edited as text.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task OnlyATextBoxIsEditedAsText()
    {
        using var pages = await OpenPages.TextAsync(1);
        var comments = pages.Tab.Annotations;
        _ = comments.AddShape(0, AnnotationKind.Rectangle, TextAt, new(TextAt.X + WrapWidth, TextAt.Y + WrapWidth));
        var shape = pages.CommentsOn(0)[0];

        using (Assert.Multiple())
        {
            await Assert.That(comments.EditText(null)).IsFalse();
            await Assert.That(comments.EditText(shape)).IsFalse();
            await Assert.That(comments.RewrapTextBox(shape, default)).IsFalse();
            await Assert.That(comments.ReformatSelected()).IsFalse();
            await Assert.That(comments.IsEditingText).IsFalse();
        }
    }

    /// <summary>Each format control writes the picked text box again in the new format.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task FormatControlsChangeThePickedTextBox()
    {
        using var pages = await OpenPages.TextAsync(1);
        var comments = AddTextBox(pages, 0);

        ((ICommand)comments.ToggleBoldCommand).Execute(null);
        ((ICommand)comments.ToggleItalicCommand).Execute(null);
        ((ICommand)comments.ToggleUnderlineCommand).Execute(null);
        ((ICommand)comments.SetAlignmentCommand).Execute(TextBoxAlignment.Center);
        ((ICommand)comments.SetLineSpacingCommand).Execute(DoubleName);
        ((ICommand)comments.SetCharacterSpacingCommand).Execute("Wide");
        ((ICommand)comments.SetTextColorCommand).Execute("Red");
        ((ICommand)comments.GrowTextCommand).Execute(null);
        var picked = comments.Selected!;
        var format = comments.TextBoxes!.GetTextBox(0, picked.Index)!.Format;

        using (Assert.Multiple())
        {
            await Assert.That(pages.CommentsOn(0).Count).IsEqualTo(1);
            await Assert.That(format).IsEqualTo(comments.CurrentTextFormat);
            await Assert.That(format.IsBold).IsTrue();
            await Assert.That(format.IsItalic).IsTrue();
            await Assert.That(format.IsUnderline).IsTrue();
            await Assert.That(format.Alignment).IsEqualTo(TextBoxAlignment.Center);
            await Assert.That(comments.IsAlignedCenter).IsTrue();
            await Assert.That(comments.IsAlignedLeft).IsFalse();
            await Assert.That(comments.IsAlignedRight).IsFalse();
            await Assert.That(comments.SpacingName).Contains(DoubleName);
            await Assert.That(comments.SpacingName).Contains("Wide");
            await Assert.That(comments.TextColorName).IsEqualTo("Red");
        }
    }

    /// <summary>The alignment buttons choose an alignment when turned on, and one stays chosen when they are turned off.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task OneAlignmentStaysChosen()
    {
        using var pages = await OpenPages.TextAsync(1);
        var comments = pages.Tab.Annotations;

        comments.IsAlignedRight = true;
        comments.IsAlignedRight = false;
        var right = comments.TextAlignment;
        comments.IsAlignedCenter = true;
        var centre = comments.TextAlignment;
        comments.IsAlignedLeft = true;

        using (Assert.Multiple())
        {
            await Assert.That(right).IsEqualTo(TextBoxAlignment.Right);
            await Assert.That(centre).IsEqualTo(TextBoxAlignment.Center);
            await Assert.That(comments.TextAlignment).IsEqualTo(TextBoxAlignment.Left);
        }
    }

    /// <summary>A name that is not offered leaves the format as it is, and the text size stays between its limits.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task UnknownNamesAndSizesPastTheLimitsAreRefused()
    {
        using var pages = await OpenPages.TextAsync(1);
        var comments = pages.Tab.Annotations;
        var before = comments.CurrentTextFormat;

        ((ICommand)comments.SetTextColorCommand).Execute(DoubleName);
        ((ICommand)comments.SetLineSpacingCommand).Execute("Red");
        ((ICommand)comments.SetCharacterSpacingCommand).Execute("Red");
        comments.FontFamilyIndex = -1;
        ((ICommand)comments.SetLineWidthCommand).Execute("Red");
        var after = comments.CurrentTextFormat;
        comments.FontSize = TextFormat.MaxFontSize;
        ((ICommand)comments.GrowTextCommand).Execute(null);
        comments.TextPoints = double.MaxValue;
        var largest = comments.FontSize;
        comments.FontSize = TextFormat.MinFontSize;
        ((ICommand)comments.ShrinkTextCommand).Execute(null);

        using (Assert.Multiple())
        {
            await Assert.That(after).IsEqualTo(before);
            await Assert.That(largest).IsEqualTo(TextFormat.MaxFontSize);
            await Assert.That(comments.FontSize).IsEqualTo(TextFormat.MinFontSize);
        }
    }

    /// <summary>A text box made narrower wraps its words to the new width, and one that only moves keeps its width.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ANarrowerTextBoxWrapsItsWords()
    {
        using var pages = await OpenPages.TextAsync(1);
        var comments = AddTextBox(pages, 0);
        var wide = comments.Selected!;

        var narrowed = comments.Move(wide, wide.Bounds with { Width = WrapWidth }, false);
        var narrow = comments.Selected!;
        var moved = comments.Move(narrow, narrow.Bounds with { Left = narrow.Bounds.Left + WrapWidth }, false);

        using (Assert.Multiple())
        {
            await Assert.That(narrowed).IsTrue();
            await Assert.That(narrow.Bounds.Height).IsGreaterThan(wide.Bounds.Height);
            await Assert.That(comments.TextBoxes!.GetTextBox(0, narrow.Index)!.WrapWidth).IsEqualTo(WrapWidth).Within(Tolerance);
            await Assert.That(moved).IsTrue();
            await Assert.That(comments.Selected!.Bounds.Width).IsEqualTo(narrow.Bounds.Width).Within(Tolerance);
        }
    }

    /// <summary>The text properties window changes the picked text box, or the text being typed, and only when it is accepted.</summary>
    /// <param name="typing">Whether text is being typed, rather than a text box picked.</param>
    /// <param name="accepted">Whether the window is accepted.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(false, true)]
    [Arguments(false, false)]
    [Arguments(true, true)]
    [Arguments(true, false)]
    public async Task TextPropertiesApplyWhenAccepted(bool typing, bool accepted)
    {
        using var pages = await OpenPages.TextAsync(1);
        var comments = AddTextBox(pages, 0);
        _ = typing && comments.EditText(comments.Selected);
        var shown = string.Empty;
        using var window = comments.TextPropertiesInteraction.RegisterHandler(context =>
        {
            shown = context.Input.Text;
            context.Input.Text = OtherWords;
            context.Input.IsBold = true;
            context.Input.WrapWidth = (decimal)WrapWidth;
            context.SetOutput(accepted);
        });

        ((ICommand)comments.EditTextPropertiesCommand).Execute(null);
        _ = typing && comments.CommitText();
        var box = comments.TextBoxes!.GetTextBox(0, comments.Selected!.Index)!;

        using (Assert.Multiple())
        {
            await Assert.That(shown).IsEqualTo(Words);
            await Assert.That(box.Text).IsEqualTo(accepted ? OtherWords : Words);
            await Assert.That(box.Format.IsBold).IsEqualTo(accepted);
            await Assert.That(box.WrapWidth).IsEqualTo(accepted ? WrapWidth : 0).Within(Tolerance);
        }
    }

    /// <summary>With no text picked or being typed, the text properties window does not open.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task TextPropertiesNeedText()
    {
        using var pages = await OpenPages.TextAsync(1);
        var comments = pages.Tab.Annotations;
        var opened = false;
        using var window = comments.TextPropertiesInteraction.RegisterHandler(context =>
        {
            opened = true;
            context.SetOutput(false);
        });

        ((ICommand)comments.EditTextPropertiesCommand).Execute(null);

        await Assert.That(opened).IsFalse();
    }

    /// <summary>Types a text box and leaves it picked.</summary>
    /// <param name="pages">The open document.</param>
    /// <param name="wrapWidth">The width its lines wrap at, or 0.</param>
    /// <returns>The document's comments.</returns>
    private static AnnotationsViewModel AddTextBox(OpenPages pages, float wrapWidth)
    {
        var comments = pages.Tab.Annotations;
        _ = comments.BeginText(0, TextAt, wrapWidth);
        comments.EditingText = Words;
        _ = comments.CommitText();
        return comments;
    }
}
