// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Forms;
using HyperPdf.Core.Geometry;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels.Viewing;
using HyperPresentation.Controls.Sheets;
using HyperPresentation.Core.Input;
using HyperPresentation.Windowing.Windows;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>An open document whose pages a test clicks, drags, points at and presses keys on, as the page view does.</summary>
internal sealed class OpenPages : IDisposable
{
    /// <summary>A word on every page of the generated documents.</summary>
    internal const string Word = "quick";

    /// <summary>Half, to find the middle of a box.</summary>
    private const float Half = 0.5F;

    /// <summary>The services.</summary>
    private readonly TestServices _test;

    /// <summary>The window's view model.</summary>
    private readonly MainViewModel _main;

    /// <summary>Initializes a new instance of the <see cref="OpenPages"/> class.</summary>
    /// <param name="test">The services.</param>
    private OpenPages(TestServices test)
    {
        _test = test;
        _main = new(test.Services);
    }

    /// <summary>Gets the document's tab.</summary>
    internal DocumentTabViewModel Tab => _main.SelectedTab!;

    /// <summary>Gets the window's view model.</summary>
    internal MainViewModel Main => _main;

    /// <summary>Gets what the page view shows besides the pages, made as a view binds to it.</summary>
    internal PageSurfaceViewModel Surface => Tab.Surface;

    /// <summary>Gets a copy of the marks over the pages, as the tab writes them to lists it uses again.</summary>
    internal SheetMark[] Marks => [.. Tab.PageMarks];

    /// <inheritdoc/>
    public void Dispose()
    {
        _main.Dispose();
        _test.Dispose();
    }

    /// <summary>Opens a generated document of plain text.</summary>
    /// <param name="pages">How many pages it has.</param>
    /// <returns>The open document.</returns>
    internal static Task<OpenPages> TextAsync(int pages) => OpenAsync(TestPdf.Create(pages));

    /// <summary>Opens a document.</summary>
    /// <param name="bytes">The document.</param>
    /// <returns>The open document.</returns>
    internal static Task<OpenPages> OpenAsync(byte[] bytes) => OpenAsync(bytes, new());

    /// <summary>Opens a document with services of the test's own.</summary>
    /// <param name="bytes">The document.</param>
    /// <param name="services">The services, which the open document then owns.</param>
    /// <returns>The open document.</returns>
    internal static async Task<OpenPages> OpenAsync(byte[] bytes, TestServices services)
    {
        var pages = new OpenPages(services);
        await TestServices.OpenAndWaitAsync(pages._main, [pages._test.CreateDocument("pages.pdf", bytes)]);
        _ = pages.Surface;
        return pages;
    }

    /// <summary>Makes a point on a page.</summary>
    /// <param name="page">The page.</param>
    /// <param name="at">The point.</param>
    /// <returns>The point as the page view gives it.</returns>
    internal static SheetPoint On(int page, PagePoint at) => new(page, at.X, at.Y);

    /// <summary>Gets the middle of a box.</summary>
    /// <param name="box">The box.</param>
    /// <returns>The middle.</returns>
    internal static PagePoint MiddleOf(PageRect box) => new(box.Left + (box.Width * Half), box.Top + (box.Height * Half));

    /// <summary>Clicks the pages.</summary>
    /// <param name="point">The point.</param>
    /// <returns>A task that ends once the click is acted on.</returns>
    internal async Task ClickAsync(SheetPoint point) => _ = await Tab.ClickPageCommand.Execute(point).ToTask();

    /// <summary>Holds a drag part way.</summary>
    /// <param name="start">Where it starts.</param>
    /// <param name="end">Where it is.</param>
    /// <returns>A task that ends once the drag is acted on.</returns>
    internal async Task HoldAsync(SheetPoint start, SheetPoint end) => _ = await Tab.ChooseOnPagesCommand.Execute(new(start, end, false)).ToTask();

    /// <summary>Lets go of a drag.</summary>
    /// <param name="start">Where it started.</param>
    /// <param name="end">Where it ends.</param>
    /// <returns>A task that ends once the drag is acted on.</returns>
    internal async Task DropAsync(SheetPoint start, SheetPoint end) => _ = await Tab.ChooseOnPagesCommand.Execute(new(start, end, true)).ToTask();

    /// <summary>Points at the pages.</summary>
    /// <param name="point">The point.</param>
    /// <returns>The pointer's shape there.</returns>
    internal async Task<PointerCursor> PointAsync(SheetPoint point)
    {
        _ = await Surface.HoverCommand.Execute(point).ToTask();
        return Surface.Cursor;
    }

    /// <summary>Presses a key on the pages.</summary>
    /// <param name="key">The key.</param>
    /// <returns>Whether the pages used it, so the view does not scroll with it.</returns>
    internal bool Press(Key key) => Press(key, KeyModifiers.None);

    /// <summary>Presses a key on the pages with modifiers held.</summary>
    /// <param name="key">The key.</param>
    /// <param name="held">The modifiers held.</param>
    /// <returns>Whether the pages used it, so the view does not scroll with it.</returns>
    internal bool Press(Key key, KeyModifiers held) => Surface.Keys.Handle(new(WindowEventKind.KeyDown, 0, 0, (uint)key, (uint)held), new(-1, 0, 0));

    /// <summary>Starts editing the content of the first page, and waits for the page to be read.</summary>
    /// <returns>The first text on the page.</returns>
    internal async Task<PageObjectInfo> EditContentAsync()
    {
        var edit = Tab.ContentEdit;
        _ = await edit.ToggleEditingCommand.Execute().ToTask();
        var editor = DocumentFeature<IPageContentEditor>.Get(Tab.TryGetDocument())!;
        var text = Array.Find(await editor.ReadObjects(0).ToTask(), static item => item.Kind == PageObjectKind.Text);
        _ = await TestWait.UntilAsync(() =>
        {
            edit.HoverAt(0, MiddleOf(text.Bounds));
            return edit.Hovered is not null;
        });
        return text;
    }

    /// <summary>Finds the box of the word on a page.</summary>
    /// <param name="page">The page.</param>
    /// <returns>The box.</returns>
    internal PageRect WordOn(int page)
    {
        var document = Tab.TryGetDocument()!;
        var found = new List<TextMatch>();
        document.Find(page, Word, default, found);
        var boxes = new List<PageRect>();
        document.GetTextBounds(page, found[0].Start, Word.Length, boxes);
        return boxes[0];
    }

    /// <summary>Gets a page's comments.</summary>
    /// <param name="page">The page.</param>
    /// <returns>The comments.</returns>
    internal List<PageAnnotation> CommentsOn(int page)
    {
        var comments = new List<PageAnnotation>();
        Tab.GetPageAnnotations(page, comments);
        return comments;
    }

    /// <summary>Gets a page's form fields.</summary>
    /// <param name="page">The page.</param>
    /// <returns>The fields.</returns>
    internal List<FormField> FieldsOn(int page)
    {
        var fields = new List<FormField>();
        DocumentFeature<IFormFiller>.Get(Tab.TryGetDocument())!.GetFields(page, fields);
        return fields;
    }
}
