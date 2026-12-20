// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Annotations;
using HyperPdf.ViewModels.Markup;
using HyperPdf.ViewModels.Viewing;
using HyperPresentation.Controls.Sheets;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Tests drawing comments on the pages with the annotation tools, by dragging and clicking.</summary>
public sealed class PageDrawingTests
{
    /// <summary>The pages in the generated document.</summary>
    private const int Pages = 2;

    /// <summary>The page drawn on.</summary>
    private const int Page = 1;

    /// <summary>Where drags start, across and down, in page units.</summary>
    private const double Near = 100;

    /// <summary>Where drags end, across and down, in page units.</summary>
    private const double Far = 200;

    /// <summary>A word on every page of the generated document.</summary>
    private const string Word = "quick";

    /// <summary>Half, to find the middle of a line.</summary>
    private const double Half = 0.5;

    /// <summary>The points traced, and the corners clicked, before a drawing is finished.</summary>
    private const int Steps = 3;

    /// <summary>How far inside a comment a drag grabs it, and how far the drag moves it, in page units.</summary>
    private const double Step = 10;

    /// <summary>Verifies the pages move under a drag only with the hand and no annotation tool.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task PointerMode_FollowsBothTools()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("mode.pdf", Pages)]);
        var tab = main.SelectedTab!;

        var reading = tab.PagePointerMode;
        tab.PageTools.PageTool = PageTool.Hand;
        var hand = tab.PagePointerMode;
        tab.Annotations.Tool = AnnotationTool.Rectangle;
        var drawing = tab.PagePointerMode;

        await Assert.That(reading).IsEqualTo(SheetPointerMode.Choose);
        await Assert.That(hand).IsEqualTo(SheetPointerMode.Pan);
        await Assert.That(drawing).IsEqualTo(SheetPointerMode.Choose);
        await Assert.That(PageDrawing.ModeOf(PageTool.SelectText, AnnotationTool.Select)).IsEqualTo(SheetPointerMode.Choose);
    }

    /// <summary>Verifies a rectangle drag outlines its box while held and adds the rectangle when let go.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ShapeDrag_OutlinesThenAdds()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("shape.pdf", Pages)]);
        var tab = main.SelectedTab!;
        tab.Annotations.Tool = AnnotationTool.Rectangle;

        _ = await tab.ChooseOnPagesCommand.Execute(Span(false)).ToTask();
        SheetMark[] held = [.. tab.PageMarks];
        _ = await tab.ChooseOnPagesCommand.Execute(Span(true)).ToTask();

        await Assert.That(held).IsEquivalentTo([new SheetMark(Page, Near, Near, Far - Near, Far - Near, SheetMarkKind.Outline)]);
        await Assert.That(KindsOn(tab)).IsEquivalentTo([AnnotationKind.Rectangle]);
        await Assert.That(tab.PageMarks).IsEmpty();
    }

    /// <summary>Verifies freehand ink shows a dot at each point while traced and becomes one ink stroke when let go.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task InkTrace_ShowsDotsThenAdds()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("ink.pdf", Pages)]);
        var tab = main.SelectedTab!;
        tab.Annotations.Tool = AnnotationTool.Draw;
        var start = new SheetPoint(Page, Near, Near);

        _ = await tab.ChooseOnPagesCommand.Execute(new(start, new(Page, Near, Far), false)).ToTask();
        _ = await tab.ChooseOnPagesCommand.Execute(new(start, new(Page, Far, Far), false)).ToTask();
        var dots = tab.Drawing.Points.Count;
        _ = await tab.ChooseOnPagesCommand.Execute(new(start, new(Page, Far, Near), true)).ToTask();

        await Assert.That(dots).IsEqualTo(Steps);
        await Assert.That(KindsOn(tab)).IsEquivalentTo([AnnotationKind.Ink]);
        await Assert.That(tab.Drawing.IsDrawing).IsFalse();
    }

    /// <summary>Verifies a highlight drag over a word marks it and lets the selection go.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task HighlightDrag_MarksTheText()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("mark.pdf", Pages)]);
        var tab = main.SelectedTab!;
        var search = tab.Search;
        search.Open();
        search.Query = Word;
        _ = await TestWait.UntilAsync(() => search.Results.Count >= Pages && !search.IsSearching);
        var hit = search.Results[^1].Hit!;
        var word = hit.Bounds[0];
        search.Close();
        var middle = word.Top + (word.Height * Half);
        tab.Annotations.Tool = AnnotationTool.Highlight;

        _ = await tab.ChooseOnPagesCommand.Execute(new(new(hit.Match.PageIndex, word.Left + 1, middle), new(hit.Match.PageIndex, word.Right - 1, middle), true)).ToTask();
        var annotations = new List<PageAnnotation>();
        tab.GetPageAnnotations(hit.Match.PageIndex, annotations);

        await Assert.That(annotations.Select(static a => a.Kind)).IsEquivalentTo([AnnotationKind.Highlight]);
        await Assert.That(tab.Selection.Anchor.Page).IsEqualTo(-1);
    }

    /// <summary>Verifies polygon corners are added a click at a time and a click near the first corner closes the polygon.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task PolygonClicks_CloseNearTheFirstCorner()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("polygon.pdf", Pages)]);
        var tab = main.SelectedTab!;
        tab.Annotations.Tool = AnnotationTool.Polygon;

        _ = await tab.ClickPageCommand.Execute(new(Page, Near, Near)).ToTask();
        _ = await tab.ClickPageCommand.Execute(new(Page, Far, Near)).ToTask();
        _ = await tab.ClickPageCommand.Execute(new(Page, Far, Far)).ToTask();
        var corners = tab.Drawing.Points.Count;
        _ = await tab.ClickPageCommand.Execute(new(Page, Near + 1, Near + 1)).ToTask();

        await Assert.That(corners).IsEqualTo(Steps);
        await Assert.That(KindsOn(tab)).IsEquivalentTo([AnnotationKind.Polygon]);
        await Assert.That(tab.PageMarks).IsEmpty();
    }

    /// <summary>Verifies a Note click opens the note panel and a Stamp click places a stamp, and neither follows anything.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ClickTools_PlaceWhatTheyMake()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("click.pdf", Pages)]);
        var tab = main.SelectedTab!;
        var annotations = tab.Annotations;

        annotations.Tool = AnnotationTool.Note;
        _ = await tab.ClickPageCommand.Execute(new(Page, Near, Near)).ToTask();
        var bubble = annotations.HasBubble;
        annotations.CloseBubble();
        annotations.Tool = AnnotationTool.Stamp;
        _ = await tab.ClickPageCommand.Execute(new(Page, Far, Far)).ToTask();

        await Assert.That(bubble).IsTrue();
        await Assert.That(KindsOn(tab)).IsEquivalentTo([AnnotationKind.Stamp]);
    }

    /// <summary>
    /// Verifies a click with no annotation tool picks the comment under it, a drag that starts on the picked comment moves it by the
    /// drag, and a click on no comment lets it go.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task PickedComment_MovesByADrag()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("move.pdf", Pages)]);
        var tab = main.SelectedTab!;
        var annotations = tab.Annotations;
        annotations.Tool = AnnotationTool.Rectangle;
        _ = await tab.ChooseOnPagesCommand.Execute(Span(true)).ToTask();
        annotations.Tool = AnnotationTool.Select;
        var drawn = new List<PageAnnotation>();
        tab.GetPageAnnotations(Page, drawn);
        var before = drawn[0].Bounds;

        // A hollow shape is picked by its outline, so the grab is on its left edge, between the grips that resize it.
        var grab = new SheetPoint(Page, before.Left + 1, before.Top + (before.Height * Half * Half));

        _ = await tab.ClickPageCommand.Execute(grab).ToTask();
        var picked = annotations.Selected;
        _ = await tab.ChooseOnPagesCommand.Execute(new(grab, new(Page, grab.X + Step, grab.Y + Step), false)).ToTask();
        SheetMark[] outline = [.. tab.PageMarks];
        _ = await tab.ChooseOnPagesCommand.Execute(new(grab, new(Page, grab.X + Step, grab.Y + Step), true)).ToTask();
        var after = annotations.Selected!.Bounds;
        _ = await tab.ClickPageCommand.Execute(new(0, Near, Near)).ToTask();

        await Assert.That(picked?.Kind).IsEqualTo(AnnotationKind.Rectangle);
        await Assert.That(outline.Length).IsEqualTo(1);
        await Assert.That(after.Left).IsEqualTo(before.Left + (float)Step);
        await Assert.That(after.Top).IsEqualTo(before.Top + (float)Step);
        await Assert.That(annotations.Selected).IsNull();
    }

    /// <summary>Gets a span from the near corner to the far corner of the page drawn on.</summary>
    /// <param name="finished">Whether the button was let go.</param>
    /// <returns>The span.</returns>
    private static SheetSpan Span(bool finished) => new(new(Page, Near, Near), new(Page, Far, Far), finished);

    /// <summary>Gets the kinds of the annotations on the page drawn on.</summary>
    /// <param name="tab">The tab.</param>
    /// <returns>The kinds.</returns>
    private static AnnotationKind[] KindsOn(DocumentTabViewModel tab)
    {
        var annotations = new List<PageAnnotation>();
        tab.GetPageAnnotations(Page, annotations);
        return [.. annotations.Select(static a => a.Kind)];
    }
}
