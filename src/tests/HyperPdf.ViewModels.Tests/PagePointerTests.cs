// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Forms;
using HyperPdf.Core.Geometry;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels.Markup;
using HyperPdf.ViewModels.Services;
using HyperPresentation.Controls.Sheets;
using HyperPresentation.Core.Input;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks what clicking, dragging and pointing at the pages does for the task and tool in hand, and the marks each leaves.</summary>
public sealed class PagePointerTests
{
    /// <summary>The pages of the documents.</summary>
    private const int Pages = 2;

    /// <summary>Where drawings start, across and down, in page units.</summary>
    private const float Near = 300;

    /// <summary>Where drawings end, across and down, in page units.</summary>
    private const float Far = 420;

    /// <summary>A place between the corner and the middle of a side.</summary>
    private const float Quarter = 0.25F;

    /// <summary>How far a drag moves something, in page units.</summary>
    private const float Step = 30;

    /// <summary>An empty place on a page.</summary>
    private static readonly SheetPoint Blank = new(0, 500, 700);

    /// <summary>A place on no page.</summary>
    private static readonly SheetPoint Nowhere = new(-1, 0, 0);

    /// <summary>Verifies a double click selects a word, a triple click its line, a Shift click extends the selection, and a plain click lets it go.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task TextClicks_SelectWordsLinesAndSpans()
    {
        using var open = await OpenPages.TextAsync(Pages);
        var tab = open.Tab;
        var document = tab.TryGetDocument();
        var on = OpenPages.On(0, OpenPages.MiddleOf(open.WordOn(0)));

        await open.ClickAsync(on with { Repeats = 1 });
        var word = tab.Selection.GetText(document);
        await open.ClickAsync(on with { Repeats = 1 + 1 });
        var line = tab.Selection.GetText(document);
        await open.ClickAsync(on);
        var plain = tab.Selection.TryGet(out _, out _);
        await open.ClickAsync(OpenPages.On(1, OpenPages.MiddleOf(open.WordOn(1))) with { Held = KeyModifiers.Shift });
        _ = tab.Selection.TryGet(out var first, out var last);
        await open.ClickAsync(Nowhere);

        await Assert.That(word).IsEqualTo(OpenPages.Word);
        await Assert.That(line).Contains(OpenPages.Word);
        await Assert.That(line.Length).IsGreaterThan(word.Length);
        await Assert.That(line).DoesNotContain("\n");
        await Assert.That(plain).IsFalse();
        await Assert.That(first.Page).IsEqualTo(0);
        await Assert.That(last.Page).IsEqualTo(1);
        await Assert.That(tab.Selection.TryGet(out _, out _)).IsFalse();
    }

    /// <summary>Verifies a click puts the text cursor there in caret mode.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task CaretMode_FollowsAClick()
    {
        using var open = await OpenPages.TextAsync(Pages);
        open.Tab.IsCaretMode = true;

        await open.ClickAsync(OpenPages.On(1, OpenPages.MiddleOf(open.WordOn(1))));

        await Assert.That(open.Tab.Caret.Page).IsEqualTo(1);
        await Assert.That(open.Marks.Count(static mark => mark.Kind == SheetMarkKind.Caret)).IsEqualTo(1);
    }

    /// <summary>Verifies the pointer's shape tells what is under it: text, a field, a hand tool, a comment's grips, and tools that draw.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Pointer_ShowsWhatIsUnderIt()
    {
        using var open = await OpenPages.OpenAsync(TestPdf.CreateForm());
        var tab = open.Tab;
        var field = OpenPages.On(0, OpenPages.MiddleOf(open.FieldsOn(0)[0].Bounds));

        var blank = await open.PointAsync(Blank);
        var onField = await open.PointAsync(field);
        var off = await open.PointAsync(Nowhere);
        tab.PageTools.PageTool = PageTool.Hand;
        var hand = await open.PointAsync(Blank);
        tab.PageTools.PageTool = PageTool.Snapshot;
        var area = await open.PointAsync(Blank);
        tab.PageTools.PageTool = PageTool.SelectText;
        tab.Annotations.Tool = AnnotationTool.Rectangle;
        var drawing = await open.PointAsync(Blank);
        tab.Annotations.Tool = AnnotationTool.Highlight;
        var marking = await open.PointAsync(Blank);
        tab.Annotations.Tool = AnnotationTool.Text;
        var writing = await open.PointAsync(Blank);
        var filling = await open.PointAsync(field);

        await Assert.That(blank).IsEqualTo(PointerCursor.Arrow);
        await Assert.That(onField).IsEqualTo(PointerCursor.Hand);
        await Assert.That(off).IsEqualTo(PointerCursor.Arrow);
        await Assert.That(hand).IsEqualTo(PointerCursor.Hand);
        await Assert.That(area).IsEqualTo(PointerCursor.Cross);
        await Assert.That(drawing).IsEqualTo(PointerCursor.Cross);
        await Assert.That(marking).IsEqualTo(PointerCursor.Arrow);
        await Assert.That(writing).IsEqualTo(PointerCursor.Text);
        await Assert.That(filling).IsEqualTo(PointerCursor.Hand);
    }

    /// <summary>Verifies text shows the text pointer, and a picked comment's grips show which way they resize.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Pointer_ShowsTextAndGrips()
    {
        using var open = await OpenPages.TextAsync(Pages);
        var picked = await PickedRectangleAsync(open);
        var middle = OpenPages.MiddleOf(picked.Bounds);

        var text = await open.PointAsync(OpenPages.On(0, OpenPages.MiddleOf(open.WordOn(0))));
        var corner = await open.PointAsync(new(0, picked.Bounds.Left, picked.Bounds.Top));
        var side = await open.PointAsync(new(0, picked.Bounds.Right, middle.Y));
        var bottom = await open.PointAsync(new(0, middle.X, picked.Bounds.Bottom));

        await Assert.That(text).IsEqualTo(PointerCursor.Text);
        await Assert.That(corner).IsEqualTo(PointerCursor.Move);
        await Assert.That(side).IsEqualTo(PointerCursor.ResizeAcross);
        await Assert.That(bottom).IsEqualTo(PointerCursor.ResizeDown);
    }

    /// <summary>Verifies a picked comment is resized by its corner, and a comment not yet picked is picked and moved by one drag.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task CommentDrags_ResizeAndMove()
    {
        using var open = await OpenPages.TextAsync(Pages);
        var picked = await PickedRectangleAsync(open);
        var corner = new SheetPoint(0, picked.Bounds.Right, picked.Bounds.Bottom);
        var to = corner with { X = corner.X + Step, Y = corner.Y + Step };
        var grips = open.Marks;

        await open.HoldAsync(corner, to);
        var held = open.Marks;
        await open.DropAsync(corner, to);
        var bigger = open.Tab.Annotations.Selected!.Bounds;
        open.Tab.Annotations.Select(null);
        var side = new SheetPoint(0, bigger.Left, bigger.Top + (bigger.Height * Quarter));
        await open.DropAsync(side, side with { X = side.X + Step });
        var moved = open.Tab.Annotations.Selected!.Bounds;

        await Assert.That(grips.Single().Kind).IsEqualTo(SheetMarkKind.Handles);
        await Assert.That(held.Single().Kind).IsEqualTo(SheetMarkKind.Outline);
        await Assert.That(held.Single().Width).IsEqualTo(picked.Bounds.Width + Step);
        await Assert.That(bigger.Width).IsEqualTo(picked.Bounds.Width + Step).Within(1);
        await Assert.That(bigger.Left).IsEqualTo(picked.Bounds.Left).Within(1);
        await Assert.That(moved.Left).IsEqualTo(bigger.Left + Step).Within(1);
        await Assert.That(moved.Width).IsEqualTo(bigger.Width).Within(1);
    }

    /// <summary>Verifies a comment dragged onto another page stays where it was.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task CommentDrag_StaysOnItsPage()
    {
        using var open = await OpenPages.TextAsync(Pages);
        var picked = await PickedRectangleAsync(open);
        var corner = new SheetPoint(0, picked.Bounds.Right, picked.Bounds.Bottom);

        await open.DropAsync(corner, new(1, Near, Near));

        await Assert.That(open.Tab.Annotations.Selected!.Bounds).IsEqualTo(picked.Bounds);
    }

    /// <summary>Verifies lines and ellipses are drawn as themselves while dragged, a level line counts, and a shaky click draws none.</summary>
    /// <param name="tool">The tool.</param>
    /// <param name="kind">The mark drawn while held.</param>
    /// <param name="drawn">The comment it makes.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(AnnotationTool.Line, SheetMarkKind.Line, AnnotationKind.Line)]
    [Arguments(AnnotationTool.Arrow, SheetMarkKind.Line, AnnotationKind.Arrow)]
    [Arguments(AnnotationTool.Ellipse, SheetMarkKind.Ellipse, AnnotationKind.Ellipse)]
    public async Task ShapeDrags_ShowTheShape(AnnotationTool tool, SheetMarkKind kind, AnnotationKind drawn)
    {
        using var open = await OpenPages.TextAsync(Pages);
        open.Tab.Annotations.Tool = tool;
        var start = new SheetPoint(0, Near, Near);
        var end = new SheetPoint(0, Far, kind == SheetMarkKind.Line ? Near : Far);

        await open.DropAsync(start, start);
        var none = open.CommentsOn(0).Count;
        await open.HoldAsync(start, end);
        var held = open.Marks;
        await open.DropAsync(Nowhere, end);
        await open.DropAsync(start, end);

        await Assert.That(none).IsEqualTo(0);
        await Assert.That(held.Single().Kind).IsEqualTo(kind);
        await Assert.That(open.CommentsOn(0).Single().Kind).IsEqualTo(drawn);
    }

    /// <summary>Verifies a polygon's next side follows the pointer, and a double click finishes it.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Polygon_FollowsThePointerAndEndsWithADoubleClick()
    {
        using var open = await OpenPages.TextAsync(Pages);
        open.Tab.Annotations.Tool = AnnotationTool.PolyLine;
        await open.ClickAsync(new(0, Near, Near));
        await open.ClickAsync(new(0, Near, Near) { Repeats = 1 });
        var first = open.Tab.Drawing.Points.Count;
        await open.ClickAsync(new(0, Far, Near));

        _ = await open.PointAsync(new(0, Far, Far));
        var lines = open.Marks.Count(static mark => mark.Kind == SheetMarkKind.Line);
        _ = await open.PointAsync(new(1, Far, Far));
        var away = open.Marks.Count(static mark => mark.Kind == SheetMarkKind.Line);
        await open.ClickAsync(new(0, Far, Far));
        await open.ClickAsync(new(0, Far, Far) { Repeats = 1 });

        await Assert.That(first).IsEqualTo(1);
        await Assert.That(lines).IsEqualTo(1 + 1);
        await Assert.That(away).IsEqualTo(1);
        await Assert.That(open.CommentsOn(0).Single().Kind).IsEqualTo(AnnotationKind.PolyLine);
    }

    /// <summary>Verifies a click on a comment with something written opens it, its badge does too, and a click on nothing closes it.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task CommentClicks_OpenWhatIsWritten()
    {
        using var open = await OpenPages.TextAsync(Pages);
        var picked = await PickedRectangleAsync(open);
        var annotations = open.Tab.Annotations;
        var side = new SheetPoint(0, picked.Bounds.Left, picked.Bounds.Top + (picked.Bounds.Height * Quarter));

        await open.ClickAsync(side);
        var silent = annotations.HasBubble;
        await open.ClickAsync(side with { Repeats = 1 });
        var asked = annotations.HasBubble;
        annotations.CloseBubble();
        _ = DocumentFeature<IAnnotationEditor>.Get(open.Tab.TryGetDocument())!.SetContents(0, picked.Index, "Check this");
        open.Tab.RemakePageMarks();
        var badge = open.Marks.Single(static mark => mark.Kind == SheetMarkKind.Label);
        await open.ClickAsync(new(0, badge.X + 1, badge.Y + 1));
        var opened = annotations.HasBubble;
        await open.ClickAsync(Blank);
        var over = await open.PointAsync(new(0, badge.X + 1, badge.Y + 1));

        await Assert.That(silent).IsFalse();
        await Assert.That(asked).IsTrue();
        await Assert.That(opened).IsTrue();
        await Assert.That(over).IsEqualTo(PointerCursor.Hand);
        await Assert.That(annotations.HasBubble).IsFalse();
        await Assert.That(annotations.Selected).IsNull();
    }

    /// <summary>Verifies a double click on a text box someone added opens it to be retyped, and a single click only picks it.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task TextBox_OpensWithADoubleClick()
    {
        using var open = await OpenPages.OpenAsync(TestPdf.CreateWithFreeText());
        var box = open.CommentsOn(0).First(static comment => comment.Kind == AnnotationKind.TextBox);
        var on = OpenPages.On(0, OpenPages.MiddleOf(box.Bounds));

        await open.ClickAsync(on);
        var single = open.Tab.Annotations.TextEdit;
        await open.ClickAsync(on with { Repeats = 1 });

        await Assert.That(single).IsNull();
        await Assert.That(open.Tab.Annotations.TextEdit).IsNotNull();
    }

    /// <summary>Verifies the Text tool fills in a form field rather than writing over it.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task TextTool_FillsInAFieldFirst()
    {
        using var open = await OpenPages.OpenAsync(TestPdf.CreateForm());
        open.Tab.Annotations.Tool = AnnotationTool.Text;
        var field = open.FieldsOn(0).First(static item => item.Kind == FormFieldKind.Text);

        await open.ClickAsync(OpenPages.On(0, OpenPages.MiddleOf(field.Bounds)));

        await Assert.That(open.Tab.Forms.Editing).IsNotNull();
        await Assert.That(open.Tab.Annotations.TextEdit).IsNull();
    }

    /// <summary>Verifies a guide is placed by a click and drawn across its page.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Guides_ArePlacedByAClick()
    {
        using var open = await OpenPages.TextAsync(Pages);
        _ = await open.Tab.Guides.StartGuidePlacementCommand.Execute(true).ToTask();
        var placing = await open.PointAsync(Blank);
        await open.ClickAsync(Blank);
        _ = await open.Tab.Guides.StartGuidePlacementCommand.Execute(false).ToTask();
        await open.ClickAsync(Blank with { Sheet = 1 });

        var marks = open.Marks;

        await Assert.That(placing).IsEqualTo(PointerCursor.Cross);
        await Assert.That(marks.Length).IsEqualTo(Pages);
        await Assert.That(marks[0].X).IsEqualTo(Blank.X);
        await Assert.That(marks[0].Width).IsEqualTo(0);
        await Assert.That(marks[1].Y).IsEqualTo(Blank.Y);
        await Assert.That(marks[1].Height).IsEqualTo(0);
    }

    /// <summary>Verifies an area is measured by clicks that follow the pointer, and a length by a drag.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Measuring_FollowsClicksAndDrags()
    {
        using var open = await OpenPages.TextAsync(Pages);
        var measure = open.Tab.Measure;
        measure.IsOn = true;
        var start = new SheetPoint(0, Near, Near);
        var end = new SheetPoint(0, Far, Near);
        await open.HoldAsync(start, end);
        var cursor = await open.PointAsync(end);
        await open.DropAsync(start, new(1, Far, Near));
        await open.DropAsync(start, end);
        var length = measure.Result;
        var marks = open.Marks;
        measure.Mode = Core.Measuring.MeasureMode.Area;
        measure.Clear();
        await open.ClickAsync(start);
        await open.ClickAsync(end);
        await open.ClickAsync(new(0, Far, Far));
        await open.ClickAsync(new(0, Far, Far) { Repeats = 1 });
        var sides = open.Marks.Count(static mark => mark.Kind == SheetMarkKind.Line);

        await Assert.That(cursor).IsEqualTo(PointerCursor.Cross);
        await Assert.That(length).IsNotEmpty();
        await Assert.That(Array.Exists(marks, mark => mark.Kind == SheetMarkKind.Label && mark.Text == length)).IsTrue();
        await Assert.That(measure.IsFinished).IsTrue();
        await Assert.That(sides).IsEqualTo(measure.Points.Count);
    }

    /// <summary>Verifies each kind of signature shows as it will look while it is placed, and follows a click and a drag.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Placement_ShowsTheMarkAndFollowsThePointer()
    {
        using var open = await OpenPages.TextAsync(Pages);
        var placing = open.Tab.FillAndSign;
        placing.IsActive = true;
        byte[] pixels = [0, 0, byte.MaxValue, 1];
        var drawn = SignatureMark.Drawn(SignatureMarkKind.Signature, [new(0, 0), new(Step, 0), new(Step, Step)], [1 + 1 + 1])!;
        var picture = new SignatureMark { Style = SignatureMarkStyle.Image, Width = 1, Height = 1, Pixels = pixels };

        _ = placing.BeginPlacement(SignatureMark.Typed(SignatureMarkKind.Initials, "GW")!);
        var typedMarks = open.Marks;
        var cursor = await open.PointAsync(Blank);
        await open.ClickAsync(new(0, Near, Near));
        var clicked = OpenPages.MiddleOf(placing.Placement!.Bounds);
        await open.HoldAsync(new(0, Near, Near), new(1, Near, Far));
        var page = placing.Placement.Page;
        _ = placing.BeginPlacement(drawn);
        var drawnMarks = open.Marks;
        _ = placing.BeginPlacement(picture);
        var pictureMarks = open.Marks;
        _ = open.Press(Key.Right);
        var after = open.Marks;

        await Assert.That(typedMarks.Select(static mark => mark.Kind)).IsEquivalentTo([SheetMarkKind.Text, SheetMarkKind.Outline]);
        await Assert.That(typedMarks[0].Text).IsEqualTo("GW");
        await Assert.That(cursor).IsEqualTo(PointerCursor.Move);
        await Assert.That(clicked.X).IsEqualTo(Near).Within(1);
        await Assert.That(page).IsEqualTo(1);
        await Assert.That(drawnMarks.Count(static mark => mark.Kind == SheetMarkKind.Line)).IsGreaterThan(1);
        await Assert.That(pictureMarks[0].Kind).IsEqualTo(SheetMarkKind.Picture);
        await Assert.That(ReferenceEquals(after[0].Picture, pictureMarks[0].Picture)).IsTrue();
    }

    /// <summary>Verifies the page's own text is pointed at, picked, moved and resized by the pointer, with its grips shown.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ContentEditing_PicksMovesAndResizes()
    {
        using var open = await OpenPages.OpenAsync(TestPdf.CreateTagged());
        var edit = open.Tab.ContentEdit;
        var text = await open.EditContentAsync();
        var middle = OpenPages.On(0, OpenPages.MiddleOf(text.Bounds));

        var cursor = await open.PointAsync(middle);
        var outlined = open.Marks;
        await open.HoldAsync(middle, middle with { Y = middle.Y + Step });
        var dragged = open.Marks;
        await open.DropAsync(middle, middle);
        var corner = new SheetPoint(0, text.Bounds.Right, text.Bounds.Bottom);
        var grip = await open.PointAsync(corner);
        await open.HoldAsync(corner, corner with { X = corner.X + Step });
        var resized = open.Marks;
        var isResizing = edit.IsResizing;
        await open.DropAsync(corner, corner);
        await open.ClickAsync(middle with { Held = KeyModifiers.Shift });
        var toggled = edit.Selected;

        await Assert.That(cursor).IsEqualTo(PointerCursor.Hand);
        await Assert.That(outlined.Single().Kind).IsEqualTo(SheetMarkKind.Outline);
        await Assert.That(dragged.Single(static mark => mark.Kind == SheetMarkKind.Handles).Y).IsEqualTo(text.Bounds.Top + Step).Within(1);
        await Assert.That(grip).IsEqualTo(PointerCursor.Move);
        await Assert.That(isResizing).IsTrue();
        await Assert.That(resized.Single(static mark => mark.Kind == SheetMarkKind.Handles).Width).IsEqualTo(text.Bounds.Width + Step).Within(1);
        await Assert.That(toggled).IsNull();
    }

    /// <summary>Verifies several picked objects are each outlined, inside one box with grips.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ContentEditing_OutlinesAGroup()
    {
        using var open = await OpenPages.OpenAsync(TestPdf.CreateTagged());
        var edit = open.Tab.ContentEdit;
        _ = await open.EditContentAsync();
        edit.HoverAt(-1, default);

        _ = open.Press(Key.A, KeyModifiers.Control);
        _ = await TestWait.UntilAsync(() => edit.PickedCount > 1);
        var marks = open.Marks;

        await Assert.That(marks.Count(static mark => mark.Kind == SheetMarkKind.Outline)).IsEqualTo(edit.PickedCount);
        await Assert.That(marks.Count(static mark => mark.Kind == SheetMarkKind.Handles)).IsEqualTo(1);
    }

    /// <summary>Verifies the reading order is numbered over the page, and a click picks the tag there.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ReadingOrder_IsNumberedAndPicked()
    {
        using var open = await OpenPages.OpenAsync(TestPdf.CreateTagged());
        var tags = open.Tab.Tags;
        _ = await tags.ToggleReadingOrderCommand.Execute().ToTask();
        _ = await TestWait.UntilAsync(() => tags.ReadingOrderPage is { Regions.Count: > 0 });
        var region = tags.ReadingOrderPage!.Regions[0];

        var marks = open.Marks;
        await open.ClickAsync(OpenPages.On(0, OpenPages.MiddleOf(region.Bounds)));

        await Assert.That(marks.Length).IsEqualTo(tags.ReadingOrderPage.Regions.Count * Pages);
        await Assert.That(marks[1].Kind).IsEqualTo(SheetMarkKind.Label);
        await Assert.That(marks[1].Text).IsEqualTo("1");
        await Assert.That(tags.SelectedItem).IsNotNull();
    }

    /// <summary>Verifies the sentence read aloud is marked, its word underlined, and the rest of the page dimmed when asked for.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ReadingAloud_MarksTheSentenceAndDimsTheRest()
    {
        var speech = new FakeSpeech(true, true);
        using var open = await OpenPages.OpenAsync(TestPdf.Create(1), new(new FallbackPlatform(), speech));
        var reader = open.Tab.ReadAloud;
        reader.DimRest = false;

        _ = await reader.ReadToEndCommand.Execute().ToTask();
        _ = await TestWait.UntilAsync(() => reader.SpokenBounds.Length > 0);
        var plain = open.Marks;
        reader.DimRest = true;
        var dimmed = open.Marks;
        speech.Release();
        _ = await reader.CloseCommand.Execute().ToTask();

        await Assert.That(plain[0].Kind).IsEqualTo(SheetMarkKind.Found);
        await Assert.That(plain.Select(static mark => mark.Kind)).DoesNotContain(SheetMarkKind.Surround);
        await Assert.That(dimmed[0].Kind).IsEqualTo(SheetMarkKind.Surround);
        await Assert.That(dimmed[0].Y).IsLessThan(plain[0].Y);
    }

    /// <summary>Verifies the places to write on a printed form are outlined only while the Text tool is on.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task PlacesToWrite_AreOutlinedForTheTextTool()
    {
        using var open = await OpenPages.OpenAsync(TestPdf.CreateFlatForm());
        var annotations = open.Tab.Annotations;
        annotations.Tool = AnnotationTool.Text;
        _ = await TestWait.UntilAsync(() => annotations.RegionsOn(0).Length > 0);
        _ = await TestWait.UntilAsync(() => open.Tab.PageMarks.Count > 0);
        var outlined = open.Marks;
        annotations.Tool = AnnotationTool.Select;

        await Assert.That(outlined.Length).IsEqualTo(annotations.RegionsOn(0).Length);
        await Assert.That(open.Marks).IsEmpty();
    }

    /// <summary>Draws a rectangle and picks it with no tool chosen.</summary>
    /// <param name="open">The open document.</param>
    /// <returns>The rectangle.</returns>
    private static async Task<PageAnnotation> PickedRectangleAsync(OpenPages open)
    {
        var annotations = open.Tab.Annotations;
        _ = annotations.AddShape(0, AnnotationKind.Rectangle, new(Near, Near), new(Far, Far));
        var bounds = open.CommentsOn(0)[0].Bounds;
        await open.ClickAsync(new(0, bounds.Left, bounds.Top + (bounds.Height * Quarter)));
        return annotations.Selected!;
    }
}
