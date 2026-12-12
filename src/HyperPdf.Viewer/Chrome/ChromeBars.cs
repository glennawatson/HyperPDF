// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Windows.Input;
using HyperPdf.ViewModels;
using HyperPdf.ViewModels.Help;
using HyperPdf.ViewModels.Viewing;
using HyperPdf.Viewer.Icons;
using HyperPdf.Viewer.Text;
using HyperPresentation.Controls.Painting;
using HyperPresentation.Core.Layout;
using HyperPresentation.Windowing.Rendering;

namespace HyperPdf.Viewer.Chrome;

/// <summary>Lays out the bars that are always in the window: the tab strip, the toolbar and the status bar.</summary>
internal static class ChromeBars
{
    /// <summary>The mark after the name of a tab with changes that are not saved.</summary>
    private const string UnsavedMark = " •";

    /// <summary>A tab is never narrower than this share of its widest size, so many tabs scroll instead of shrinking to nothing.</summary>
    private const int NarrowestShare = 3;

    /// <summary>Makes a number that changes whenever what the bars show changes, so they are only laid out again when needed.</summary>
    /// <param name="main">The main view model.</param>
    /// <param name="size">The window size in device pixels.</param>
    /// <param name="scale">The display scale.</param>
    /// <param name="sidebarVersion">The version of the side panel's scroll position and open bookmarks.</param>
    /// <returns>The number.</returns>
    internal static int Stamp(MainViewModel main, SurfaceSize size, double scale, int sidebarVersion)
    {
        var hash = default(HashCode);
        hash.Add(size.Width);
        hash.Add(size.Height);
        hash.Add(scale);
        hash.Add(sidebarVersion);
        var tabs = main.Tabs;
        hash.Add(tabs.Count);
        for (var i = 0; i < tabs.Count; i++)
        {
            var tab = tabs[i];
            hash.Add(RuntimeHelpers.GetHashCode(tab));
            hash.Add(RuntimeHelpers.GetHashCode(tab.Title));
            hash.Add(tab.HasUnsavedChanges);
        }

        if (main.SelectedTab is { } selected)
        {
            hash.Add(RuntimeHelpers.GetHashCode(selected));
            hash.Add(selected.CurrentPageIndex);
            hash.Add(selected.PageCount);
            hash.Add(selected.Zoom);
            hash.Add(selected.IsLoaded);
            hash.Add(selected.ShowsChrome);
            hash.Add(selected.SidebarVisible);
            hash.Add((int)selected.SidebarMode);
            hash.Add(RuntimeHelpers.GetHashCode(selected.Thumbnails));
            AddMarks(ref hash, selected);
            AddEditing(ref hash, selected);
            hash.Add(RuntimeHelpers.GetHashCode(selected.Outline));
            hash.Add(selected.SelectedOutlineItem is { } bookmark ? RuntimeHelpers.GetHashCode(bookmark) : 0);
        }

        if (main.StatusMessage is { } status)
        {
            hash.Add(RuntimeHelpers.GetHashCode(status));
        }

        return hash.ToHashCode();
    }

    /// <summary>Lays the bars out.</summary>
    /// <param name="items">Receives the controls, back to front.</param>
    /// <param name="main">The main view model.</param>
    /// <param name="look">The text measurer and the sizes.</param>
    /// <param name="sidebar">The side panel's scroll position.</param>
    /// <param name="size">The window size in device pixels.</param>
    /// <param name="actions">The commands of the window's own controls.</param>
    /// <param name="document">The generated document layout.</param>
    /// <returns>The part of the window left for the pages, in device pixels, and what the side panel lists.</returns>
    internal static BarLayout Build(List<ChromeItem> items, MainViewModel main, ChromeLook look, SidebarView sidebar, SurfaceSize size, ChromeActions actions, DocumentView document)
    {
        items.Clear();

        // A presentation puts every bar away, and reading mode keeps one slim bar with the way back, as the old window did.
        if (main.SelectedTab is { ShowsChrome: false } fullView)
        {
            document.Header.Hide();
            document.Arrange(main, new(0, 0, size.Width, size.Height), 0, look);
            if (document.Reading.IsVisible)
            {
                WindowFrame.AddButtons(items, look, size.Width, actions);
                document.AddReadingTargets(items, fullView);
            }

            return new(document.Documents.Bounds, sidebar with { Bounds = default });
        }

        AddTabs(items, main, look, size.Width, actions);
        var top = document.Header.Arrange(main, look, size.Width, actions);
        if (main.SelectedTab is { IsLoaded: true } shown)
        {
            top += ChromeToolBars.Add(items, shown, look, top, size.Width, actions);
        }

        var area = new LayoutRect(0, top, size.Width, Math.Max(0, size.Height - top));
        var tab = main.SelectedTab;
        var sidebarWidth = tab is { SidebarVisible: true, IsLoaded: true } ? Math.Min(look.Metrics.SidebarWidth, area.Width) : 0;
        document.Arrange(main, area, sidebarWidth, look);
        document.Header.AddTargets(items, actions);
        if (sidebarWidth == 0 || tab is null)
        {
            return new(document.Documents.Bounds, sidebar with { Bounds = default });
        }

        var panel = ChromeSidebar.Build(items, tab, sidebar, look, document.Sidebar.Bounds, actions, main.SidebarFollowsPage);
        return new(document.Documents.Bounds, panel);
    }

    /// <summary>Gets the style bar text is measured with. The colour is chosen when the text is drawn.</summary>
    /// <param name="metrics">The sizes.</param>
    /// <returns>The style.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static TextStyle Style(in ChromeMetrics metrics) => new(metrics.TextSize, false, 0);

    /// <summary>Adds what the edit bar shows to the stamp: whether the page's own content is being edited, whether something is picked, and whether there is an edit to undo or redo.</summary>
    /// <param name="hash">The stamp so far.</param>
    /// <param name="tab">The tab shown.</param>
    private static void AddEditing(ref HashCode hash, DocumentTabViewModel tab)
    {
        var edit = tab.ContentEditIfMade;
        hash.Add(edit is { IsEditing: true });
        if (edit is not { IsEditing: true })
        {
            return;
        }

        hash.Add(edit.Selected is not null);
        hash.Add(edit.TextEdit is not null);

        // A tab whose pages have not been managed has nothing to undo, and reading the page tools here would make them for every tab shown.
        hash.Add(tab.PagesInUse is { } pages && ((ICommand)pages.UndoCommand).CanExecute(null));
        hash.Add(tab.PagesInUse is { } managed && ((ICommand)managed.RedoCommand).CanExecute(null));
    }

    /// <summary>Adds what the marking bar and the notes, files and layers lists show to the stamp.</summary>
    /// <param name="hash">The stamp so far.</param>
    /// <param name="tab">The tab shown.</param>
    private static void AddMarks(ref HashCode hash, DocumentTabViewModel tab)
    {
        // Each of these view models is made the first time it is read, so one the side panel has not shown yet is left alone.
        if (tab.SidebarVisible)
        {
            hash.Add(tab.SidebarMode switch
            {
                ViewModels.Sidebar.SidebarMode.Annotations => tab.Annotations.VisibleItems.Count,
                ViewModels.Sidebar.SidebarMode.Attachments => tab.Attachments.Items.Count,
                ViewModels.Sidebar.SidebarMode.Layers => tab.Layers.Items.Count,
                _ => 0,
            });
        }

        // A tab whose annotation tools have not been used shows none of their state.
        if (tab.AnnotationsInUse is not { } marks)
        {
            return;
        }

        hash.Add(marks.IsAnnotating);
        hash.Add((int)marks.Tool);
        hash.Add(marks.Color);
        hash.Add(marks.LineWidth);
        hash.Add(marks.CanUndo);
        hash.Add(marks.CanRedo);
        hash.Add(marks.Selected is { } picked ? RuntimeHelpers.GetHashCode(picked) : 0);
    }

    /// <summary>Adds the tab strip.</summary>
    /// <param name="items">Receives the controls.</param>
    /// <param name="main">The main view model.</param>
    /// <param name="look">The text measurer and the sizes.</param>
    /// <param name="width">The window width.</param>
    /// <param name="actions">The commands of the window's own controls.</param>
    private static void AddTabs(List<ChromeItem> items, MainViewModel main, ChromeLook look, int width, ChromeActions actions)
    {
        var runs = look.Runs;
        var metrics = look.Metrics;
        items.Add(new(ChromeItemKind.Panel, null, 0, string.Empty, new(0, 0, width, metrics.TabHeight), true, false));
        var tabs = main.Tabs;
        var closeWidth = metrics.TabHeight - metrics.Gap - metrics.Gap;
        var newTabWidth = metrics.TabHeight;

        // A window the system gives no title bar keeps its own buttons at the right of the strip, and the tabs have the rest.
        var room = width - newTabWidth - WindowFrame.ButtonsWidth(look);
        WindowFrame.AddButtons(items, look, width, actions);
        var tabWidth = tabs.Count == 0 ? 0 : Math.Min(metrics.TabWidth, Math.Max(Math.Max(closeWidth + metrics.Padding, metrics.TabWidth / NarrowestShare), room / tabs.Count));

        // With more tabs than fit at the narrowest width, the strip scrolls just far enough to keep the chosen tab in view.
        var chosen = main.SelectedTab is { } selectedTab ? tabs.IndexOf(selectedTab) : -1;
        var scroll = Math.Max(0, ((chosen + 1) * tabWidth) - room);
        var style = Style(metrics);
        var x = -scroll;
        for (var i = 0; i < tabs.Count; i++, x += tabWidth)
        {
            if (x + tabWidth <= 0 || x >= room)
            {
                continue;
            }

            var tab = tabs[i];
            var name = tab.HasUnsavedChanges ? string.Concat(tab.Title, UnsavedMark) : tab.Title;
            var textRoom = tabWidth - metrics.Padding - closeWidth - metrics.Gap;
            var selected = ReferenceEquals(tab, main.SelectedTab);
            items.Add(new(ChromeItemKind.Tab, actions.SelectTab, i, ChromeText.Fit(name, style, textRoom, runs), new(x, 0, tabWidth, metrics.TabHeight), true, selected) { Parameter = tab });
            var close = TabPainter.CloseBounds(look.Document.Host.Look, items[^1].Bounds);
            items.Add(new(ChromeItemKind.Button, main.CloseTabCommand, i, UiText.Get("Close tab"), close, true, false)
            {
                Parameter = tab,
                Icon = ChromeIcon.Close,
                Hosted = true,
                HidesText = true,
                Help = Descriptions.CloseTab,
            });
        }

        var open = new LayoutRect(Math.Min(x, room), 0, newTabWidth, metrics.TabHeight);
        items.Add(new(ChromeItemKind.Button, main.OpenCommand, 0, UiText.Get("Open"), open, true, false) { Icon = ChromeIcon.Add, HidesText = true });
    }
}
