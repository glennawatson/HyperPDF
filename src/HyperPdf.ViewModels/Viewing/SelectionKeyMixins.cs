// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.ViewModels.Markup;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Advanced;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Runs the keys that act on whatever is picked.</summary>
internal static class SelectionKeyMixins
{
    /// <summary>Runs a command that takes no value, when there is one.</summary>
    /// <param name="command">The command, or <see langword="null"/> when the key does nothing now.</param>
    internal static void RunForKey(ReactiveCommand<RxVoid, RxVoid>? command)
    {
        if (command is null)
        {
            return;
        }

        ImmutableReturnRxVoidSignal.Instance.InvokeCommand(command).Dispose();
    }

    /// <summary>Runs the keys that act on whatever is picked.</summary>
    /// <param name="tab">The tab of the open document.</param>
    extension(DocumentTabViewModel tab)
    {
        /// <summary>Ends a presentation or reading mode, whose bars are hidden, or else Focus Mode.</summary>
        internal void EndFullView()
        {
            if (!tab.IsPresenting && !tab.IsReading)
            {
                tab.FocusMode.IsOn = false;
                return;
            }

            RunForKey(tab.IsPresenting ? tab.StopPresentingCommand : tab.ReadModeCommand);
        }

        /// <summary>Removes the picked mark or page object, or else the chosen bookmark, tag or pages of the side panel.</summary>
        internal void RemovePicked()
        {
            if (tab.AnnotationsInUse is { Selected: not null } marks)
            {
                Signal.Return<AnnotationItemViewModel?>(null).InvokeCommand(marks.DeleteCommand).Dispose();
                return;
            }

            if (tab.IsEditingContent)
            {
                RunForKey(tab.ContentEdit.RemovePickedCommand);
                return;
            }

            if (!tab.SidebarVisible)
            {
                return;
            }

            RunForKey(tab.SidebarMode switch
            {
                SidebarMode.Outline => tab.OutlineEditing.RemoveCommand,
                SidebarMode.Tags => tab.Tags.RemoveCommand,
                SidebarMode.Thumbnails => tab.Pages.DeleteCommand,
                _ => null,
            });
        }

        /// <summary>Moves the chosen bookmark, tag or page one place up.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void MovePickedUp() => RunForKey(!tab.SidebarVisible ? null : tab.SidebarMode switch
        {
            SidebarMode.Outline => tab.OutlineEditing.MoveUpCommand,
            SidebarMode.Tags => tab.Tags.MoveUpCommand,
            SidebarMode.Thumbnails when !tab.IsEditingContent => tab.Pages.MoveEarlierCommand,
            _ => null,
        });

        /// <summary>Moves the chosen bookmark, tag or page one place down.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void MovePickedDown() => RunForKey(!tab.SidebarVisible ? null : tab.SidebarMode switch
        {
            SidebarMode.Outline => tab.OutlineEditing.MoveDownCommand,
            SidebarMode.Tags => tab.Tags.MoveDownCommand,
            SidebarMode.Thumbnails when !tab.IsEditingContent => tab.Pages.MoveLaterCommand,
            _ => null,
        });

        /// <summary>Puts the chosen bookmark or tag inside the one above it.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void NestPicked() => RunForKey(!tab.SidebarVisible ? null : tab.SidebarMode switch
        {
            SidebarMode.Outline => tab.OutlineEditing.IndentCommand,
            SidebarMode.Tags => tab.Tags.NestCommand,
            _ => null,
        });

        /// <summary>Brings the chosen bookmark or tag out of the one it is inside.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void UnnestPicked() => RunForKey(!tab.SidebarVisible ? null : tab.SidebarMode switch
        {
            SidebarMode.Outline => tab.OutlineEditing.OutdentCommand,
            SidebarMode.Tags => tab.Tags.UnnestCommand,
            _ => null,
        });
    }
}
