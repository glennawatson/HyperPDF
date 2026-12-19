// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPdf.ViewModels.Dialogs;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>The headers of the window's tabs: the menu of one tab, and moving a tab along the strip with the menu rather than by dragging.</summary>
[DebuggerDisplay("TabHeadersViewModel: {Menu.Length} menu entries")]
public sealed partial class TabHeadersViewModel : ReactiveObject
{
    /// <summary>The window.</summary>
    private readonly MainViewModel _owner;

    /// <summary>Initializes a new instance of the <see cref="TabHeadersViewModel"/> class.</summary>
    /// <param name="owner">The window.</param>
    public TabHeadersViewModel(MainViewModel owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        _owner = owner;
    }

    /// <summary>Gets the menu of the tab it was last asked for.</summary>
    [Reactive]
    public partial MenuEntry[] Menu { get; private set; } = [];

    /// <summary>Fills the menu for a tab.</summary>
    /// <param name="tab">The tab under the pointer.</param>
    [ReactiveCommand]
    private void PrepareMenu(DocumentTabViewModel? tab) => Menu = tab is null ? [] : TabContextMenus.ForTab(_owner, tab);

    /// <summary>Moves a tab one place towards the start.</summary>
    /// <param name="tab">The tab.</param>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void MoveEarlier(DocumentTabViewModel tab) => Move(tab, -1);

    /// <summary>Moves a tab one place towards the end.</summary>
    /// <param name="tab">The tab.</param>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void MoveLater(DocumentTabViewModel tab) => Move(tab, 1);

    /// <summary>Moves a tab along the strip. A place outside the strip changes nothing.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="by">How many places, negative towards the start.</param>
    private void Move(DocumentTabViewModel tab, int by)
    {
        var index = _owner.Tabs.IndexOf(tab);
        _owner.MoveTab(index, index + by);
    }
}
