// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPdf.ViewModels.Dialogs;
using HyperPdf.ViewModels.Markup;
using HyperPdf.ViewModels.Reading;
using HyperPresentation.Controls.Sheets;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>
/// The commands the tool bar holds for tools that are made on first use. The tool bar is laid out for every tab shown, so a
/// button that held the tool's own command would make the tool for a tab that never uses it.
/// </summary>
public sealed partial class DocumentTabViewModel
{
    /// <summary>Turns Focus Mode on or off.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ToggleFocusMode() => DoneSignal.Instance.InvokeCommand(FocusMode.ToggleCommand).Dispose();

    /// <summary>Starts or ends marking the pages.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ToggleAnnotating() => RunForKey(AnnotationsInUse is { IsAnnotating: true } marks ? marks.DoneCommand : Annotations.StartCommand);

    /// <summary>Starts or ends Fill and Sign.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ToggleFillAndSign() => DoneSignal.Instance.InvokeCommand(FillAndSign.ToggleCommand).Dispose();

    /// <summary>Starts or ends editing the page's own content.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ToggleContentEditing() => DoneSignal.Instance.InvokeCommand(ContentEdit.ToggleEditingCommand).Dispose();

    /// <summary>Goes where a link or a bookmark points.</summary>
    /// <param name="target">The place.</param>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void FollowLink(LinkTarget target) => Navigate(target);

    /// <summary>
    /// Acts on a click on a page: an annotation tool places what it makes or adds a polygon corner there, and otherwise the link
    /// under the click is followed, if there is one.
    /// </summary>
    /// <param name="point">The point clicked, in page units from the page's top left corner.</param>
    [ReactiveCommand]
    private void ClickPage(SheetPoint point)
    {
        // A click lets go of selected text, as in any reader.
        if (Selection.Anchor.Page >= 0)
        {
            Selection.Clear();
            RefreshPageMarks();
        }

        if (AnnotationsInUse is { } annotations && PageDrawing.Click(annotations, Drawing, point))
        {
            RefreshPageMarks();
            return;
        }

        if (PageDrawing.Pick(this, point, _pickScratch))
        {
            return;
        }

        if (!point.IsOnSheet || TryGetDocument() is not { IsDisposed: false } document || point.Sheet >= document.PageCount)
        {
            return;
        }

        ClickFieldOrLink(document, point);
    }

    /// <summary>Acts on a click on a plain place on a page: a form field is filled in, otherwise a link is followed.</summary>
    /// <param name="document">The document.</param>
    /// <param name="point">The point clicked.</param>
    private void ClickFieldOrLink(IDocument document, SheetPoint point)
    {
        var at = new PagePoint((float)point.X, (float)point.Y);
        if (Forms.HitTest(point.Sheet, at) is { } field && Forms.Activate(field))
        {
            return;
        }

        if (PointMenus.LinkAt(document, point.Sheet, at) is { } link)
        {
            Navigate(link.Target);
        }
    }

    /// <summary>
    /// Acts on a drag over the pages for the tool chosen. An annotation tool draws with it. Otherwise the Select Text tool selects
    /// the text it covers, and the Zoom to Area and Snapshot tools outline the box it covers, then zoom to it or save it as a
    /// picture when the button is let go.
    /// </summary>
    /// <param name="span">The span dragged.</param>
    /// <returns>A signal that ends once the drag is acted on.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> ChooseOnPages(SheetSpan span)
    {
        if (TryGetDocument() is not { IsDisposed: false } document)
        {
            return DoneSignal.Instance;
        }

        if (AnnotationsInUse is not { } annotations)
        {
            return ChooseWithPageTool(document, span);
        }

        if (annotations.Tool != AnnotationTool.Select)
        {
            var drawn = PageDrawing.Drag(annotations, Drawing, Selection, document, span);
            RefreshPageMarks();
            return drawn;
        }

        if (PageDrawing.Move(annotations, Drawing, span))
        {
            RefreshPageMarks();
            return DoneSignal.Instance;
        }

        return ChooseWithPageTool(document, span);
    }

    /// <summary>
    /// Keeps what a drag on the pages does in step with the page tool and the annotation tool. The annotation tool is followed
    /// from when the tools are first used, and a change of tool drops a drawing that was not finished.
    /// </summary>
    /// <returns>The subscription.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IDisposable FollowPointerMode() =>
        PageTools.WhenChanged(static p => p.PageTool)
            .CombineLatest(
                this.WhenChanged(static t => t.AnnotationsInUse)
                    .SwitchMap(static marks => marks is null ? Signal.Return(AnnotationTool.Select) : marks.WhenChanged(static m => m.Tool)),
                PageDrawing.ModeOf)
            .SubscribeSafe(
                mode =>
                {
                    PagePointerMode = mode;
                    if (!Drawing.IsDrawing)
                    {
                        return;
                    }

                    Drawing.Clear();
                    RefreshPageMarks();
                },
                ErrorTrace.Write);

    /// <summary>Acts on a drag for the page tool chosen, when no annotation tool is.</summary>
    /// <param name="document">The document.</param>
    /// <param name="span">The span dragged.</param>
    /// <returns>A signal that ends once the drag is acted on.</returns>
    private IObservable<RxVoid> ChooseWithPageTool(IDocument document, in SheetSpan span)
    {
        var tool = PageTools.PageTool;
        if (tool == PageTool.SelectText)
        {
            if (PageTextChoosing.Follow(Selection, document, span))
            {
                RefreshPageMarks();
            }

            return DoneSignal.Instance;
        }

        if (tool is not (PageTool.ZoomArea or PageTool.Snapshot))
        {
            return DoneSignal.Instance;
        }

        var area = SheetArea.Between(span.Start, span.End);
        Drawing.Box = span.IsFinished ? default : area;
        RefreshPageMarks();
        if (!span.IsFinished || !area.IsUsable)
        {
            return DoneSignal.Instance;
        }

        if (tool == PageTool.Snapshot)
        {
            return SaveSnapshot(document, area);
        }

        ShownArea = area;
        return DoneSignal.Instance;
    }

    /// <summary>Asks where to save a snapshot of an area, then renders and writes it there on the pool.</summary>
    /// <param name="document">The document.</param>
    /// <param name="area">The area.</param>
    /// <returns>A signal that ends once the picture is saved, or the reader chose no file.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> SaveSnapshot(IDocument document, SheetArea area) =>
        PageTools.SaveImageInteraction.Handle(PageTools.SnapshotName).ToSignal()
            .Where(static path => path is { Length: > 0 })
            .SwitchMap(path => Signal.Start(() => PageSnapshots.Save(Required.Value(path), document, area), TaskPoolSequencer.Default))
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Catch<RxVoid, Exception>(static error =>
            {
                ErrorTrace.Write(error);
                return DoneSignal.Instance;
            });

    /// <summary>Puts the selected text on the clipboard.</summary>
    /// <returns>A signal that ends once the text is copied, or at once when nothing is selected.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> CopySelection()
    {
        var text = Selection.GetText(TryGetDocument());
        return text.Length == 0 ? DoneSignal.Instance : CopyText(text);
    }

    /// <summary>Fills the page menu for what is under the point a right click or the Menu key asks for, before the menu opens.</summary>
    /// <param name="point">The point, in page units from the page's top left corner, or on no page.</param>
    [ReactiveCommand]
    private void PreparePageMenu(SheetPoint point) =>
        PageMenu = PointMenus.At(this, point.Sheet, new((float)point.X, (float)point.Y), CopyTextCommand);

    /// <summary>Puts text on the clipboard, such as a link's address.</summary>
    /// <param name="text">The text.</param>
    /// <returns>A signal that ends once the text is copied.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> CopyText(string text) => CopyTextInteraction.Handle(text).ToSignal().Select(static _ => RxVoid.Default);

    /// <summary>Starts or stops organising the pages. Starting shows the pages in the side panel, where they are chosen.</summary>
    [ReactiveCommand]
    private void ToggleOrganisePages()
    {
        Pages.ToggleOrganising();
        if (!Pages.IsOrganising)
        {
            return;
        }

        SidebarMode = SidebarMode.Thumbnails;
        SidebarVisible = true;
    }

    /// <summary>Prints the document.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Print() => DoneSignal.Instance.InvokeCommand(Printing.PrintCommand).Dispose();

    /// <summary>Opens or closes Read Aloud.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ToggleReadAloud() => DoneSignal.Instance.InvokeCommand(ReadAloud.ToggleCommand).Dispose();
}
