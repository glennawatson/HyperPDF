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

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Does what the chosen tool does with a press or a drag on the pages.</summary>
internal static class PageToolMixins
{
    /// <summary>Does what the chosen tool does with a press or a drag on the pages.</summary>
    /// <param name="tab">The tab of the open document.</param>
    extension(DocumentTabViewModel tab)
    {
        /// <summary>
        /// Acts on a click on a page: an annotation tool places what it makes or adds a polygon corner there, and otherwise the link
        /// under the click is followed, if there is one.
        /// </summary>
        /// <param name="point">The point clicked, in page units from the page's top left corner.</param>
        internal void PressPage(SheetPoint point)
        {
            // A click lets go of selected text, as in any reader.
            if (tab.Selection.Anchor.Page >= 0)
            {
                tab.Selection.Clear();
                tab.RefreshPageMarks();
            }

            if (tab.AnnotationsInUse is { } annotations && PageDrawing.Click(annotations, tab.Drawing, point))
            {
                tab.RefreshPageMarks();
                return;
            }

            if (PageDrawing.Pick(tab, point, tab.PickScratch))
            {
                return;
            }

            if (!point.IsOnSheet || tab.TryGetDocument() is not { IsDisposed: false } document || point.Sheet >= document.PageCount)
            {
                return;
            }

            tab.ClickFieldOrLink(document, point);
        }

        /// <summary>
        /// Acts on a drag over the pages for the tool chosen. An annotation tool draws with it. Otherwise the Select Text tool selects
        /// the text it covers, and the Zoom to Area and Snapshot tools outline the box it covers, then zoom to it or save it as a
        /// picture when the button is let go.
        /// </summary>
        /// <param name="span">The span dragged.</param>
        /// <returns>A signal that ends once the drag is acted on.</returns>
        internal IObservable<RxVoid> TakeSpan(in SheetSpan span)
        {
            if (tab.TryGetDocument() is not { IsDisposed: false } document)
            {
                return DoneSignal.Instance;
            }

            if (tab.AnnotationsInUse is not { } annotations)
            {
                return tab.ChooseWithPageTool(document, span);
            }

            if (annotations.Tool != AnnotationTool.Select)
            {
                var drawn = PageDrawing.Drag(annotations, tab.Drawing, tab.Selection, document, span);
                tab.RefreshPageMarks();
                return drawn;
            }

            if (PageDrawing.Move(annotations, tab.Drawing, span))
            {
                tab.RefreshPageMarks();
                return DoneSignal.Instance;
            }

            return tab.ChooseWithPageTool(document, span);
        }

        /// <summary>
        /// Keeps what a drag on the pages does in step with the page tool and the annotation tool. The annotation tool is followed
        /// from when the tools are first used, and a change of tool drops a drawing that was not finished.
        /// </summary>
        /// <returns>The subscription.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal IDisposable FollowPointerMode() =>
            tab.PageTools.WhenChanged(static p => p.PageTool)
                .CombineLatest(
                    tab.WhenChanged(static t => t.AnnotationsInUse)
                        .SwitchMap(static marks => marks is null ? Signal.Return(AnnotationTool.Select) : marks.WhenChanged(static m => m.Tool)),
                    PageDrawing.ModeOf)
                .SubscribeSafe(
                    mode =>
                    {
                        tab.PagePointerMode = mode;
                        if (!tab.Drawing.IsDrawing)
                        {
                            return;
                        }

                        tab.Drawing.Clear();
                        tab.RefreshPageMarks();
                    },
                    ErrorTrace.Write);

        /// <summary>Starts or stops organising the pages. Starting shows the pages in the side panel, where they are chosen.</summary>
        internal void SwitchOrganising()
        {
            tab.Pages.ToggleOrganising();
            if (!tab.Pages.IsOrganising)
            {
                return;
            }

            tab.SidebarMode = SidebarMode.Thumbnails;
            tab.SidebarVisible = true;
        }

        /// <summary>Acts on a click on a plain place on a page: a form field is filled in, otherwise a link is followed.</summary>
        /// <param name="document">The document.</param>
        /// <param name="point">The point clicked.</param>
        private void ClickFieldOrLink(IDocument document, SheetPoint point)
        {
            var at = new PagePoint((float)point.X, (float)point.Y);
            if (tab.Forms.HitTest(point.Sheet, at) is { } field && tab.Forms.Activate(field))
            {
                return;
            }

            if (PointMenus.LinkAt(document, point.Sheet, at) is { } link)
            {
                tab.Navigate(link.Target);
            }
        }

        /// <summary>Acts on a drag for the page tool chosen, when no annotation tool is.</summary>
        /// <param name="document">The document.</param>
        /// <param name="span">The span dragged.</param>
        /// <returns>A signal that ends once the drag is acted on.</returns>
        private IObservable<RxVoid> ChooseWithPageTool(IDocument document, in SheetSpan span)
        {
            var tool = tab.PageTools.PageTool;
            if (tool == PageTool.SelectText)
            {
                if (PageTextChoosing.Follow(tab.Selection, document, span))
                {
                    tab.RefreshPageMarks();
                }

                return DoneSignal.Instance;
            }

            if (tool is not (PageTool.ZoomArea or PageTool.Snapshot))
            {
                return DoneSignal.Instance;
            }

            var area = SheetArea.Between(span.Start, span.End);
            tab.Drawing.Box = span.IsFinished ? default : area;
            tab.RefreshPageMarks();
            if (!span.IsFinished || !area.IsUsable)
            {
                return DoneSignal.Instance;
            }

            if (tool == PageTool.Snapshot)
            {
                return tab.SaveSnapshot(document, area);
            }

            tab.ShownArea = area;
            return DoneSignal.Instance;
        }

        /// <summary>Asks where to save a snapshot of an area, then renders and writes it there on the pool.</summary>
        /// <param name="document">The document.</param>
        /// <param name="area">The area.</param>
        /// <returns>A signal that ends once the picture is saved, or the reader chose no file.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private IObservable<RxVoid> SaveSnapshot(IDocument document, SheetArea area) =>
            tab.PageTools.SaveImageInteraction.Handle(tab.PageTools.SnapshotName).ToSignal()
                .Where(static path => path is { Length: > 0 })
                .SwitchMap(path => Signal.Start(() => PageSnapshots.Save(Required.Value(path), document, area), TaskPoolSequencer.Default))
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Catch<RxVoid, Exception>(static error =>
                {
                    ErrorTrace.Write(error);
                    return DoneSignal.Instance;
                });
    }
}
