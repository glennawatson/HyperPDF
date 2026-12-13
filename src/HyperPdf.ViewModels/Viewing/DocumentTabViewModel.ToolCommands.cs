// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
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
        if (!point.IsOnSheet || TryGetDocument() is not { IsDisposed: false } document || point.Sheet >= document.PageCount)
        {
            return;
        }

        var at = new PagePoint((float)point.X, (float)point.Y);
        foreach (var link in document.GetLinks(point.Sheet))
        {
            if (!link.Bounds.Contains(at))
            {
                continue;
            }

            Navigate(link.Target);
            return;
        }
    }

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
