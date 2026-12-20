// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.ViewModels.Viewing;

namespace HyperPdf.ViewModels.Dialogs;

/// <summary>Builds the menu shown by a right-click on the header of a tab.</summary>
public static class TabContextMenus
{
    /// <summary>Lists what can be done to a tab, whether or not it is the one shown.</summary>
    /// <param name="main">The window.</param>
    /// <param name="tab">The tab under the pointer.</param>
    /// <returns>The menu entries.</returns>
    public static MenuEntry[] ForTab(MainViewModel main, DocumentTabViewModel tab)
    {
        ArgumentNullException.ThrowIfNull(main);
        ArgumentNullException.ThrowIfNull(tab);
        var index = main.Tabs.IndexOf(tab);
        var several = main.Tabs.Count > 1;
        var headers = main.TabHeaders;
        return
        [
            MenuEntry.Item(UiText.Get("_Close"), "Ctrl+W", main.CloseTabCommand, tab, true, "Close"),
            MenuEntry.Item(UiText.Get("Close _Other Tabs"), null, main.CloseOtherTabsCommand, tab, several),
            MenuEntry.Item(UiText.Get("Close _All Tabs"), null, main.CloseAllTabsCommand, null, true),
            MenuEntry.Separator(),
            MenuEntry.Item(UiText.Get("_Save"), null, tab.SaveCommand, null, tab.HasUnsavedChanges, "Save"),
            MenuEntry.Item(UiText.Get("Re_load"), null, tab.ReloadCommand, null, tab.IsLoaded, "Redo"),
            MenuEntry.Separator(),
            MenuEntry.Item(UiText.Get("Move the Tab _Earlier"), null, headers.MoveEarlierCommand, tab, index > 0, "Back"),
            MenuEntry.Item(UiText.Get("Move the Tab La_ter"), null, headers.MoveLaterCommand, tab, index >= 0 && index < main.Tabs.Count - 1, "Forward"),
        ];
    }
}
