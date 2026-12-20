// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>
/// The window's one side panel: whether it is shown, how wide it is and which list it shows. Every document shares it, so the panel stays
/// where it is when the reader changes tab and only what is listed in it changes.
/// </summary>
[DebuggerDisplay("SidePanelState: {Mode}, shown {IsShown}, {Width} wide")]
public sealed partial class SidePanelState : ReactiveObject
{
    /// <summary>Initializes a new instance of the <see cref="SidePanelState"/> class.</summary>
    /// <param name="isShown">Whether the panel starts shown.</param>
    /// <param name="width">The panel's width, or <see langword="null"/> for the width the layout gives it.</param>
    /// <param name="followsPage">Whether the list of pages follows the page being read.</param>
    internal SidePanelState(bool isShown, double? width, bool followsPage)
    {
        IsShown = isShown;
        FollowsPage = followsPage;
        Width = width ?? double.NaN;
    }

    /// <summary>Gets or sets a value indicating whether the panel is shown.</summary>
    [Reactive]
    public partial bool IsShown { get; set; }

    /// <summary>Gets or sets the list the panel shows.</summary>
    [Reactive]
    public partial SidebarMode Mode { get; set; }

    /// <summary>Gets or sets a value indicating whether the list of pages scrolls to keep the page being read in view.</summary>
    [Reactive]
    public partial bool FollowsPage { get; set; }

    /// <summary>Gets or sets the panel's width in units of the display scale, or NaN for the width the layout gives it.</summary>
    [Reactive]
    public partial double Width { get; set; }

    /// <summary>Turns following the page being read on or off.</summary>
    [ReactiveCommand]
    private void ToggleFollowPage() => FollowsPage = !FollowsPage;
}
