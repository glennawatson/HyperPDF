// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Media;
using HyperPdf.ViewModels.Sidebar;

namespace HyperPdf.Viewer.Chrome;

/// <summary>The bar under the toolbar that plays sound and film: what is playing, how far it is, and the buttons that move it.</summary>
internal static class ChromeMediaBar
{
    /// <summary>Tells whether the bar is shown: the player was made and has something loaded in it.</summary>
    /// <param name="media">The sound and film of the tab shown.</param>
    /// <returns><see langword="true"/> when the bar is shown.</returns>
    internal static bool IsShown(DocumentMediaViewModel media) => media.HasPlayer && media.Player.State != MediaPlayerState.Idle;
}
