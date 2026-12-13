// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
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
    private void ToggleFocusMode() => Signal.Return(RxVoid.Default).InvokeCommand(FocusMode.ToggleCommand).Dispose();

    /// <summary>Starts or ends Fill and Sign.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ToggleFillAndSign() => Signal.Return(RxVoid.Default).InvokeCommand(FillAndSign.ToggleCommand).Dispose();

    /// <summary>Starts or ends editing the page's own content.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ToggleContentEditing() => Signal.Return(RxVoid.Default).InvokeCommand(ContentEdit.ToggleEditingCommand).Dispose();

    /// <summary>Goes where a link or a bookmark points.</summary>
    /// <param name="target">The place.</param>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void FollowLink(LinkTarget target) => Navigate(target);

    /// <summary>Follows the link under a click on a page, if there is one; a click anywhere else does nothing.</summary>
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

        if (!point.IsOnSheet || TryGetDocument() is not { IsDisposed: false } document || point.Sheet >= document.PageCount)
        {
            return;
        }

        if (PointMenus.LinkAt(document, point.Sheet, new((float)point.X, (float)point.Y)) is { } link)
        {
            Navigate(link.Target);
        }
    }

    /// <summary>Selects the text a drag over the pages covers while the Select Text tool is on.</summary>
    /// <param name="span">The span dragged.</param>
    [ReactiveCommand]
    private void ChooseOnPages(SheetSpan span)
    {
        if (PageTools.PageTool != PageTool.SelectText || TryGetDocument() is not { IsDisposed: false } document)
        {
            return;
        }

        if (PageTextChoosing.Follow(Selection, document, span))
        {
            RefreshPageMarks();
        }
    }

    /// <summary>Puts the selected text on the clipboard.</summary>
    /// <returns>A signal that ends once the text is copied, or at once when nothing is selected.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> CopySelection()
    {
        var text = Selection.GetText(TryGetDocument());
        return text.Length == 0 ? Signal.Return(RxVoid.Default) : CopyText(text);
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
    private void Print() => Signal.Return(RxVoid.Default).InvokeCommand(Printing.PrintCommand).Dispose();

    /// <summary>Opens or closes Read Aloud.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ToggleReadAloud() => Signal.Return(RxVoid.Default).InvokeCommand(ReadAloud.ToggleCommand).Dispose();
}
