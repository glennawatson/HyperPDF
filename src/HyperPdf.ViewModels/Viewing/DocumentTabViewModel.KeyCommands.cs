// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.ViewModels.Markup;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>
/// The commands of keys whose meaning depends on what the reader is doing: the page object or mark that is picked, or else the
/// list the side panel shows.
/// </summary>
public sealed partial class DocumentTabViewModel
{
    /// <summary>Gets whether the tab is read, presented or shown in Focus Mode, which is what leaving the full view ends.</summary>
    private IObservable<bool> CanLeaveFullView =>
        this.WhenChanged(static t => t.FocusModeIfMade)
            .SwitchMap(static focus => focus is null ? Signal.Return(false) : focus.WhenChanged(static f => f.IsOn))
            .CombineLatest(
                this.WhenChanged(static t => t.IsPresenting, static t => t.IsReading, static (presenting, reading) => presenting || reading),
                static (focused, full) => focused || full);

    /// <summary>Gets a value indicating whether the page's own content is being edited.</summary>
    private bool IsEditingContent => ContentEditIfMade?.IsEditing == true;

    /// <summary>Runs a command that takes no value, when there is one.</summary>
    /// <param name="command">The command, or <see langword="null"/> when the key does nothing now.</param>
    private static void RunForKey(ReactiveCommand<RxVoid, RxVoid>? command)
    {
        if (command is null)
        {
            return;
        }

        DoneSignal.Instance.InvokeCommand(command).Dispose();
    }

    /// <summary>Takes back the last change: to the page's own content while it is edited, and to the marks otherwise.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Undo() => RunForKey(IsEditingContent ? Pages.UndoCommand : Annotations.UndoCommand);

    /// <summary>Makes the last change taken back again.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Redo() => RunForKey(IsEditingContent ? Pages.RedoCommand : Annotations.RedoCommand);

    /// <summary>Ends a presentation or reading mode, whose bars are hidden, or else Focus Mode.</summary>
    [ReactiveCommand(CanExecute = nameof(CanLeaveFullView))]
    private void LeaveFullView()
    {
        if (!IsPresenting && !IsReading)
        {
            FocusMode.IsOn = false;
            return;
        }

        RunForKey(IsPresenting ? StopPresentingCommand : ReadModeCommand);
    }

    /// <summary>Removes the picked mark or page object, or else the chosen bookmark, tag or pages of the side panel.</summary>
    [ReactiveCommand]
    private void RemoveSelection()
    {
        if (AnnotationsInUse is { Selected: not null } marks)
        {
            Signal.Return<AnnotationItemViewModel?>(null).InvokeCommand(marks.DeleteCommand).Dispose();
            return;
        }

        if (IsEditingContent)
        {
            RunForKey(ContentEdit.RemovePickedCommand);
            return;
        }

        if (!SidebarVisible)
        {
            return;
        }

        RunForKey(SidebarMode switch
        {
            SidebarMode.Outline => OutlineEditing.RemoveCommand,
            SidebarMode.Tags => Tags.RemoveCommand,
            SidebarMode.Thumbnails => Pages.DeleteCommand,
            _ => null,
        });
    }

    /// <summary>Renames the chosen bookmark.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void RenameSelection() => RunForKey(SidebarVisible && SidebarMode == SidebarMode.Outline ? OutlineEditing.RenameCommand : null);

    /// <summary>Moves the chosen bookmark, tag or page one place up.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void MoveSelectionUp() => RunForKey(!SidebarVisible ? null : SidebarMode switch
    {
        SidebarMode.Outline => OutlineEditing.MoveUpCommand,
        SidebarMode.Tags => Tags.MoveUpCommand,
        SidebarMode.Thumbnails when !IsEditingContent => Pages.MoveEarlierCommand,
        _ => null,
    });

    /// <summary>Moves the chosen bookmark, tag or page one place down.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void MoveSelectionDown() => RunForKey(!SidebarVisible ? null : SidebarMode switch
    {
        SidebarMode.Outline => OutlineEditing.MoveDownCommand,
        SidebarMode.Tags => Tags.MoveDownCommand,
        SidebarMode.Thumbnails when !IsEditingContent => Pages.MoveLaterCommand,
        _ => null,
    });

    /// <summary>Puts the chosen bookmark or tag inside the one above it.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void NestSelection() => RunForKey(!SidebarVisible ? null : SidebarMode switch
    {
        SidebarMode.Outline => OutlineEditing.IndentCommand,
        SidebarMode.Tags => Tags.NestCommand,
        _ => null,
    });

    /// <summary>Brings the chosen bookmark or tag out of the one it is inside.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void UnnestSelection() => RunForKey(!SidebarVisible ? null : SidebarMode switch
    {
        SidebarMode.Outline => OutlineEditing.OutdentCommand,
        SidebarMode.Tags => Tags.UnnestCommand,
        _ => null,
    });
}
