// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>Brings the sidebar list of a tab up to date when its panel is shown.</summary>
internal static class TabSidebarPane
{
    /// <summary>Brings the annotation or layer list up to date when its panel is shown; both skip work while hidden.</summary>
    /// <param name="tab">The tab.</param>
    internal static void Show(DocumentTabViewModel tab)
    {
        if (tab.IsAnnotationsMode)
        {
            _ = tab.Annotations.ShowItems();
            return;
        }

        if (tab.IsLayersMode)
        {
            tab.Layers.ShowForPage();
        }
    }
}
