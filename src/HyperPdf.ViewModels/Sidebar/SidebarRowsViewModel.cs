// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPdf.ViewModels.Dialogs;
using HyperPdf.ViewModels.Markup;
using HyperPdf.ViewModels.Viewing;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>The rows of the side panel's lists: the comment chosen in its list, and the menu of the chosen row in whichever list is shown.</summary>
[DebuggerDisplay("SidebarRowsViewModel: {Menu.Length} menu entries")]
public sealed partial class SidebarRowsViewModel : ReactiveObject, IDisposable
{
    /// <summary>The owning tab.</summary>
    private readonly DocumentTabViewModel _owner;

    /// <summary>The comments followed.</summary>
    private readonly MultipleDisposable _subscriptions = [];

    /// <summary>Initializes a new instance of the <see cref="SidebarRowsViewModel"/> class.</summary>
    /// <param name="owner">The owning tab.</param>
    public SidebarRowsViewModel(DocumentTabViewModel owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        _owner = owner;
        _subscriptions.Add(
            owner.WhenChanged(static tab => tab.AnnotationsInUse)
                .KeepNotNull()
                .SwitchMap(static marks => marks.WhenChanged(static m => m.Selected).Select(selected => CommentRows.Find(marks.VisibleItems, selected)))
                .SubscribeSafe(row => Comment = row, ErrorTrace.Write));
        _subscriptions.Add(this.WhenChanged(static rows => rows.Comment).KeepNotNull().SubscribeSafe(GoTo, ErrorTrace.Write));
    }

    /// <summary>Gets or sets the comment chosen in the list of comments. Choosing one goes to it on its page, and choosing one on a page chooses it here.</summary>
    [Reactive]
    public partial AnnotationItemViewModel? Comment { get; set; }

    /// <summary>Gets the menu of the chosen row, filled by <see cref="PrepareMenuCommand"/>; empty when the row has none.</summary>
    [Reactive]
    public partial MenuEntry[] Menu { get; private set; } = [];

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _subscriptions.Dispose();

    /// <summary>Fills the menu for the row chosen in the list shown.</summary>
    [ReactiveCommand]
    private void PrepareMenu() => Menu = [.. SidebarContextMenus.ForRow(_owner, CurrentRow()) ?? []];

    /// <summary>Gets what the chosen row of the list shown stands for.</summary>
    /// <returns>The row, or <see langword="null"/> when none is chosen or the list's rows have no menu.</returns>
    private object? CurrentRow() => _owner.SidebarMode switch
    {
        SidebarMode.Thumbnails => _owner.SelectedThumbnail,
        SidebarMode.Outline => _owner.SelectedOutlineItem,
        SidebarMode.Annotations => Comment,
        SidebarMode.Attachments => _owner.Attachments.Selected,
        SidebarMode.Layers => _owner.Layers.SelectedLayer,
        SidebarMode.Tags => _owner.Tags.SelectedItem,
        SidebarMode.Media => _owner.Media.Selected,
        _ => null,
    };

    /// <summary>Goes to a comment chosen in the list. One chosen on a page is in view already, so the page stays where it is.</summary>
    /// <param name="comment">The comment.</param>
    private void GoTo(AnnotationItemViewModel comment)
    {
        var marks = _owner.Annotations;
        if (comment.Annotation == marks.Selected)
        {
            return;
        }

        marks.Select(comment.Annotation);
        _owner.NavigateTo(comment.Annotation.PageIndex, comment.Annotation.Bounds, 0);
    }
}
