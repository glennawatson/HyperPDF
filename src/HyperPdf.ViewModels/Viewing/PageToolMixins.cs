// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core;
using HyperPdf.Core.Documents;
using HyperPdf.ViewModels.Markup;
using HyperPdf.ViewModels.Reading;
using HyperPresentation.Controls.Sheets;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Advanced;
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
        /// Acts on a click on a page for the task and the tool in hand, and otherwise picks the comment, fills in the field, follows
        /// the link or chooses the text under it.
        /// </summary>
        /// <param name="point">The point clicked, in page units from the page's top left corner.</param>
        internal void PressPage(in SheetPoint point)
        {
            if (tab.TryGetDocument() is not { IsDisposed: false } document)
            {
                return;
            }

            PageClicks.Click(tab, document, point);
            tab.RefreshPageMarks();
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
                return ImmutableReturnRxVoidSignal.Instance;
            }

            var isFirst = tab.Drawing.IsFirst(span);
            if (PageDrags.Task(tab, span, isFirst))
            {
                tab.RefreshPageMarks();
                return ImmutableReturnRxVoidSignal.Instance;
            }

            if (tab.AnnotationsInUse is { } annotations && annotations.Tool != AnnotationTool.Select)
            {
                var drawn = PageDrawing.Drag(annotations, tab.Drawing, tab.Selection, document, span);
                tab.RefreshPageMarks();
                return drawn;
            }

            if (tab.PageTools.PageTool == PageTool.SelectText && CommentDrags.Follow(tab, document, span, isFirst))
            {
                tab.RefreshPageMarks();
                return ImmutableReturnRxVoidSignal.Instance;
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

                return ImmutableReturnRxVoidSignal.Instance;
            }

            if (tool is not (PageTool.ZoomArea or PageTool.Snapshot))
            {
                return ImmutableReturnRxVoidSignal.Instance;
            }

            var area = SheetArea.Between(span.Start, span.End);
            tab.Drawing.Box = span.IsFinished ? default : area;
            tab.RefreshPageMarks();
            if (!span.IsFinished || !area.IsUsable)
            {
                return ImmutableReturnRxVoidSignal.Instance;
            }

            if (tool == PageTool.Snapshot)
            {
                return tab.SaveSnapshot(document, area);
            }

            tab.ShownArea = area;
            return ImmutableReturnRxVoidSignal.Instance;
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
                    return ImmutableReturnRxVoidSignal.Instance;
                });
    }
}
