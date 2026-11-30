// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Layout;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>How a tab looked before presenting, restored when presenting ends.</summary>
/// <param name="ZoomMode">The zoom mode.</param>
/// <param name="Zoom">The zoom, for a free zoom.</param>
/// <param name="PageByPage">Whether pages were shown one at a time.</param>
/// <param name="SidebarVisible">Whether the sidebar was shown.</param>
[DebuggerDisplay("PresentationState: {ZoomMode} page by page={PageByPage}")]
public readonly record struct PresentationState(ZoomMode ZoomMode, double Zoom, bool PageByPage, bool SidebarVisible)
{
    /// <summary>Puts a tab's view back as it was before presenting.</summary>
    /// <param name="tab">The tab.</param>
    public void Restore(DocumentTabViewModel tab)
    {
        ArgumentNullException.ThrowIfNull(tab);
        tab.SidebarVisible = SidebarVisible;
        tab.IsPageByPage = PageByPage;
        if (ZoomMode == ZoomMode.Free)
        {
            tab.SetZoom(Zoom);
            return;
        }

        tab.ZoomMode = ZoomMode;
    }
}
