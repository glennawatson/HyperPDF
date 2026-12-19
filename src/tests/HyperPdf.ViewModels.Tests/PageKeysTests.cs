// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Annotations;
using HyperPdf.Core.Forms;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels.Markup;
using HyperPresentation.Controls.Sheets;
using HyperPresentation.Core.Input;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks what each key does on the pages for the task in hand, and which are left to scroll them.</summary>
public sealed class PageKeysTests
{
    /// <summary>The pages of the documents.</summary>
    private const int Pages = 3;

    /// <summary>Where drawings start, across and down, in page units.</summary>
    private const double Near = 100;

    /// <summary>Where drawings end, across and down, in page units.</summary>
    private const double Far = 220;

    /// <summary>Verifies keys with nothing to act on are left to the page view and the menus.</summary>
    /// <param name="key">The key.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(Key.Down)]
    [Arguments(Key.Tab)]
    [Arguments(Key.Space)]
    [Arguments(Key.Enter)]
    [Arguments(Key.Escape)]
    [Arguments(Key.Home)]
    public async Task PlainReading_LeavesTheKey(Key key)
    {
        using var open = await OpenPages.TextAsync(Pages);

        await Assert.That(open.Press(key)).IsFalse();
    }

    /// <summary>Verifies Tab walks the form's fields both ways, Space ticks a box, Enter opens a list, and Escape leaves the field.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task FormKeys_MoveTickOpenAndLeave()
    {
        using var open = await OpenPages.OpenAsync(TestPdf.CreateForm());
        var forms = open.Tab.Forms;
        var fields = open.FieldsOn(0);
        forms.Focus(fields[0]);

        var next = open.Press(Key.Tab);
        var ring = open.Marks;
        var box = forms.Focused!;
        var ticked = open.Press(Key.Space);
        var isTicked = open.FieldsOn(0).First(static field => field.Kind == FormFieldKind.CheckBox).IsChecked;
        var shown = open.Surface.Goal;
        _ = open.Press(Key.Tab);
        var list = forms.Focused!;
        var opened = open.Press(Key.Enter);
        var choosing = forms.Choosing;
        _ = open.Press(Key.Tab, KeyModifiers.Shift);
        var back = forms.Focused;
        var left = open.Press(Key.Escape);

        await Assert.That(ring.Single().Kind).IsEqualTo(SheetMarkKind.Outline);
        await Assert.That(next).IsTrue();
        await Assert.That(box.Kind).IsEqualTo(FormFieldKind.CheckBox);
        await Assert.That(ticked).IsTrue();
        await Assert.That(isTicked).IsTrue();
        await Assert.That(shown.IsGentle).IsTrue();
        await Assert.That(list.Kind).IsEqualTo(FormFieldKind.ComboBox);
        await Assert.That(opened).IsTrue();
        await Assert.That(choosing).IsNotNull();
        await Assert.That(back?.Kind).IsEqualTo(FormFieldKind.CheckBox);
        await Assert.That(left).IsTrue();
        await Assert.That(forms.Focused).IsNull();
    }

    /// <summary>Verifies the arrow keys move the text cursor, Shift selects with it, and it is drawn and kept in view.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task CaretMode_MovesAndSelects()
    {
        using var open = await OpenPages.TextAsync(Pages);
        var tab = open.Tab;
        tab.IsCaretMode = true;
        var start = tab.Caret;
        var drawn = open.Marks;

        var moved = open.Press(Key.Right);
        var after = tab.Caret;
        _ = open.Press(Key.Right, KeyModifiers.Shift);
        _ = open.Press(Key.Right, KeyModifiers.Shift);
        var selected = tab.Selection.TryGet(out var first, out var last);
        _ = open.Press(Key.Down);
        _ = open.Press(Key.Up);
        _ = open.Press(Key.Left);
        var chord = open.Press(Key.Right, KeyModifiers.Control);

        await Assert.That(start.Page).IsEqualTo(0);
        await Assert.That(drawn.Single().Kind).IsEqualTo(SheetMarkKind.Caret);
        await Assert.That(moved).IsTrue();
        await Assert.That(after.Char).IsEqualTo(1);
        await Assert.That(selected).IsTrue();
        await Assert.That(last.Char - first.Char).IsEqualTo(1 + 1);
        await Assert.That(tab.Selection.TryGet(out _, out _)).IsFalse();
        await Assert.That(open.Surface.Goal.IsGentle).IsTrue();
        await Assert.That(chord).IsFalse();
    }

    /// <summary>Verifies the text cursor stays at the start of the document, where its keys are still its own.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task CaretMode_StopsAtTheStart()
    {
        using var open = await OpenPages.TextAsync(1);
        open.Tab.IsCaretMode = true;

        var used = open.Press(Key.Left);

        await Assert.That(used).IsTrue();
        await Assert.That(open.Tab.Caret.Char).IsEqualTo(0);
    }

    /// <summary>Verifies Up and Down change the speed while the pages scroll by themselves, and Escape stops them.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task AutoScroll_ChangesSpeedAndStops()
    {
        using var open = await OpenPages.TextAsync(Pages);
        var tools = open.Tab.PageTools;
        tools.IsAutoScrolling = true;
        var usual = tools.AutoScrollSpeed;

        _ = open.Press(Key.Up);
        _ = open.Press(Key.Plus);
        var fast = tools.AutoScrollSpeed;
        _ = open.Press(Key.Down);
        _ = open.Press(Key.Minus);
        _ = open.Press(Key.Down);
        var slow = tools.AutoScrollSpeed;
        var other = open.Press(Key.Home);
        var stopped = open.Press(Key.Escape);

        await Assert.That(fast).IsEqualTo(usual + 1 + 1);
        await Assert.That(slow).IsEqualTo(usual - 1);
        await Assert.That(other).IsFalse();
        await Assert.That(stopped).IsTrue();
        await Assert.That(tools.IsAutoScrolling).IsFalse();
    }

    /// <summary>Verifies the keys move, resize, turn the page of, place and cancel the initials being placed.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Placement_FollowsItsKeys()
    {
        using var open = await OpenPages.TextAsync(Pages);
        var placing = open.Tab.FillAndSign;
        placing.IsActive = true;
        var mark = SignatureMark.Typed(SignatureMarkKind.Initials, "GW")!;
        _ = placing.BeginPlacement(mark);
        var start = placing.Placement!.Bounds;

        _ = open.Press(Key.Right);
        var moved = placing.Placement.Bounds;
        _ = open.Press(Key.Right, KeyModifiers.Shift);
        var nudged = placing.Placement.Bounds;
        _ = open.Press(Key.Plus);
        var bigger = placing.Placement.Bounds;
        _ = open.Press(Key.Minus);
        _ = open.Press(Key.PageDown);
        var page = placing.Placement.Page;
        _ = open.Press(Key.PageUp);
        var other = open.Press(Key.Home);
        var placed = open.Press(Key.Enter);
        var comments = open.CommentsOn(0).Count;
        _ = placing.BeginPlacement(mark);
        var cancelled = open.Press(Key.Escape);

        await Assert.That(moved.Left).IsEqualTo(start.Left + SignatureMarkLayout.MoveStep);
        await Assert.That(nudged.Left).IsEqualTo(moved.Left + SignatureMarkLayout.FineMoveStep);
        await Assert.That(bigger.Width).IsGreaterThan(nudged.Width);
        await Assert.That(page).IsEqualTo(1);
        await Assert.That(other).IsFalse();
        await Assert.That(placed).IsTrue();
        await Assert.That(comments).IsEqualTo(1);
        await Assert.That(cancelled).IsTrue();
        await Assert.That(placing.Placement).IsNull();
    }

    /// <summary>Verifies Enter finishes a measurement, and Escape clears it and then puts the tool away.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Measuring_FinishesClearsAndEnds()
    {
        using var open = await OpenPages.TextAsync(Pages);
        var measure = open.Tab.Measure;
        measure.IsOn = true;
        await open.ClickAsync(new(0, Near, Near));
        await open.ClickAsync(new(0, Far, Near));

        var finished = open.Press(Key.Enter);
        var isFinished = measure.IsFinished;
        _ = open.Press(Key.Escape);
        var afterClear = measure.Points.Count;
        var stillOn = measure.IsOn;
        _ = open.Press(Key.Escape);

        await Assert.That(finished).IsTrue();
        await Assert.That(isFinished).IsTrue();
        await Assert.That(afterClear).IsEqualTo(0);
        await Assert.That(stillOn).IsTrue();
        await Assert.That(measure.IsOn).IsFalse();
        await Assert.That(open.Press(Key.Enter)).IsFalse();
    }

    /// <summary>Verifies a polygon's last corner is taken back with Backspace, Escape gives it up, and Enter finishes it.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Polygon_TakesBackGivesUpAndFinishes()
    {
        using var open = await OpenPages.TextAsync(Pages);
        open.Tab.Annotations.Tool = AnnotationTool.Polygon;
        SheetPoint[] corners = [new(0, Near, Near), new(0, Far, Near), new(0, Far, Far), new(0, Near, Far)];
        await ClickAllAsync(open, corners);

        _ = open.Press(Key.Back);
        var left = open.Tab.Drawing.Points.Count;
        var givenUp = open.Press(Key.Escape);
        var none = open.Tab.Drawing.Points.Count;
        await open.ClickAsync(corners[0]);
        _ = open.Press(Key.Back);
        var afterOnly = open.Tab.Drawing.IsDrawing;
        await ClickAllAsync(open, corners);
        var finished = open.Press(Key.Enter);

        await Assert.That(left).IsEqualTo(corners.Length - 1);
        await Assert.That(givenUp).IsTrue();
        await Assert.That(none).IsEqualTo(0);
        await Assert.That(afterOnly).IsFalse();
        await Assert.That(finished).IsTrue();
        await Assert.That(open.CommentsOn(0).Single().Kind).IsEqualTo(AnnotationKind.Polygon);
    }

    /// <summary>Verifies the arrow keys move the picked comment, Escape puts the tool away and lets the comment go, and is then left to the window.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task PickedComment_MovesAndIsLetGo()
    {
        using var open = await OpenPages.TextAsync(Pages);
        var annotations = open.Tab.Annotations;
        _ = annotations.AddShape(0, AnnotationKind.Rectangle, new((float)Near, (float)Near), new((float)Far, (float)Far));
        annotations.Select(open.CommentsOn(0)[0]);
        var before = annotations.Selected!.Bounds;

        var moved = open.Press(Key.Down);
        var after = annotations.Selected!.Bounds;
        var letGo = open.Press(Key.Escape);

        await Assert.That(moved).IsTrue();
        await Assert.That(after.Top).IsEqualTo(before.Top + SignatureMarkLayout.MoveStep);
        await Assert.That(letGo).IsTrue();
        await Assert.That(annotations.Selected).IsNull();
        await Assert.That(open.Press(Key.Escape)).IsFalse();
        await Assert.That(open.Press(Key.Down)).IsFalse();
    }

    /// <summary>Verifies Enter retypes the picked text box, and does nothing to a comment without text of its own.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Enter_RetypesOnlyATextBox()
    {
        using var open = await OpenPages.OpenAsync(TestPdf.CreateWithFreeText());
        var annotations = open.Tab.Annotations;
        var box = open.CommentsOn(0).First(static comment => comment.Kind == AnnotationKind.TextBox);
        _ = annotations.AddShape(0, AnnotationKind.Rectangle, new((float)Near, (float)Near), new((float)Far, (float)Far));
        annotations.Select(open.CommentsOn(0).First(static comment => comment.Kind == AnnotationKind.Rectangle));
        var shape = open.Press(Key.Enter);
        annotations.Select(box);
        var typed = open.Press(Key.Enter);

        await Assert.That(shape).IsFalse();
        await Assert.That(typed).IsTrue();
        await Assert.That(annotations.TextEdit).IsNotNull();
    }

    /// <summary>Verifies Control and A selects every page's text, Escape lets it go, and Escape puts a page tool and a guide away first.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task SelectAllAndEscape_WorkOnTheText()
    {
        using var open = await OpenPages.TextAsync(Pages);
        var tab = open.Tab;

        var all = open.Press(Key.A, KeyModifiers.Control);
        _ = tab.Selection.TryGet(out var first, out var last);
        _ = await tab.Guides.StartGuidePlacementCommand.Execute(true).ToTask();
        _ = open.Press(Key.Escape);
        var guide = tab.Guides.PlaceVerticalGuide;
        tab.PageTools.PageTool = PageTool.Hand;
        _ = open.Press(Key.Escape);
        var tool = tab.PageTools.PageTool;
        var kept = tab.Selection.TryGet(out _, out _);
        var letGo = open.Press(Key.Escape);

        await Assert.That(all).IsTrue();
        await Assert.That(first.Page).IsEqualTo(0);
        await Assert.That(last.Page).IsEqualTo(Pages - 1);
        await Assert.That(guide).IsNull();
        await Assert.That(tool).IsEqualTo(PageTool.SelectText);
        await Assert.That(kept).IsTrue();
        await Assert.That(letGo).IsTrue();
        await Assert.That(tab.Selection.TryGet(out _, out _)).IsFalse();
    }

    /// <summary>Verifies the keys of editing the page's content pick, move, copy, paste, cut, retype and let go.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ContentEditing_FollowsItsKeys()
    {
        using var open = await OpenPages.OpenAsync(TestPdf.CreateTagged());
        var edit = open.Tab.ContentEdit;
        var text = await open.EditContentAsync();
        await open.ClickAsync(OpenPages.On(0, OpenPages.MiddleOf(text.Bounds)));
        var picked = edit.Selected;

        var retyping = open.Press(Key.Enter);
        var typed = edit.TextEdit;
        _ = open.Press(Key.Escape);
        var copied = open.Press(Key.C, KeyModifiers.Control);
        var every = open.Press(Key.A, KeyModifiers.Control);
        _ = await TestWait.UntilAsync(() => edit.PickedCount > 1);
        var count = edit.PickedCount;
        var chord = open.Press(Key.B, KeyModifiers.Control);
        _ = open.Press(Key.Escape);
        var arrow = open.Press(Key.Left);
        var pasted = open.Press(Key.V, KeyModifiers.Control);
        _ = await TestWait.UntilAsync(() => edit.Status == "Pasted.");

        await Assert.That(picked).IsNotNull();
        await Assert.That(retyping).IsTrue();
        await Assert.That(typed).IsNotNull();
        await Assert.That(copied).IsTrue();
        await Assert.That(pasted).IsTrue();
        await Assert.That(every).IsTrue();
        await Assert.That(count).IsGreaterThan(1);
        await Assert.That(chord).IsFalse();
        await Assert.That(arrow).IsFalse();
    }

    /// <summary>Clicks several places in turn.</summary>
    /// <param name="open">The open document.</param>
    /// <param name="points">The places.</param>
    /// <returns>A task that ends after the last click.</returns>
    private static async Task ClickAllAsync(OpenPages open, SheetPoint[] points)
    {
        foreach (var point in points)
        {
            await open.ClickAsync(point);
        }
    }
}
