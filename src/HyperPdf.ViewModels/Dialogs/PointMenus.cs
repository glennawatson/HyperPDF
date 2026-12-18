// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Windows.Input;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPdf.ViewModels.Reading;
using HyperPdf.ViewModels.Viewing;

namespace HyperPdf.ViewModels.Dialogs;

/// <summary>Builds the right-click menu for a point on a page: a comment's, a link's, or the page's own.</summary>
public static class PointMenus
{
    /// <summary>Builds the menu for what is under a point; a comment under it is selected first, as clicking it would.</summary>
    /// <param name="tab">The document tab.</param>
    /// <param name="page">The page, or -1 for a point beside the pages, which gets the current page's menu.</param>
    /// <param name="point">The point on the page, in page units from its top left corner.</param>
    /// <param name="copy">The command that copies text, for a link's address.</param>
    /// <returns>The entries, each disabled one without its command so it cannot run.</returns>
    public static MenuEntry[] At(DocumentTabViewModel tab, int page, PagePoint point, ICommand copy)
    {
        ArgumentNullException.ThrowIfNull(tab);
        ArgumentNullException.ThrowIfNull(copy);
        if (tab.TryGetDocument() is not { IsDisposed: false } document || document.PageCount == 0)
        {
            return [];
        }

        // Selected text wins, as the reader right-clicks to copy or mark what they chose.
        if (tab.Selection.TryGet(out var start, out var end))
        {
            return Runnable(ContextMenus.ForSelection(tab, copy, tab.Selection.GetText(document), SelectedLines(tab.Selection, document, start.Page, end.Page), start));
        }

        if (page < 0 || page >= document.PageCount)
        {
            return Runnable(ContextMenus.ForPage(tab, new(tab.CurrentPageIndex, default)));
        }

        var location = new PageLocation(page, point);
        var annotations = tab.Annotations;
        if (annotations.HitTest(page, point) is { } hit)
        {
            annotations.Select(hit);
            return Runnable(ContextMenus.ForAnnotation(annotations, hit));
        }

        return LinkAt(document, page, point) is { } link
            ? Runnable(ContextMenus.ForLink(tab, link, location, copy))
            : Runnable(ContextMenus.ForPage(tab, location));
    }

    /// <summary>Finds the link under a point on a page.</summary>
    /// <param name="document">The document.</param>
    /// <param name="page">The page.</param>
    /// <param name="point">The point, in page units.</param>
    /// <returns>The link, or <see langword="null"/> when there is none.</returns>
    public static PageLink? LinkAt(IDocument document, int page, PagePoint point)
    {
        ArgumentNullException.ThrowIfNull(document);
        foreach (var link in document.GetLinks(page))
        {
            if (link.Bounds.Contains(point))
            {
                return link;
            }
        }

        return null;
    }

    /// <summary>Gets the selected lines of each page the selection covers, as the ways to mark text take them.</summary>
    /// <param name="selection">The selection.</param>
    /// <param name="document">The document.</param>
    /// <param name="first">The first page selected.</param>
    /// <param name="last">The last page selected.</param>
    /// <returns>Each page's lines.</returns>
    private static Dictionary<int, List<PageRect>> SelectedLines(TextSelection selection, IDocument document, int first, int last)
    {
        var lines = new Dictionary<int, List<PageRect>>(last - first + 1);
        for (var page = first; page <= last; page++)
        {
            lines[page] = [.. selection.GetRects(document, page)];
        }

        return lines;
    }

    /// <summary>Takes the command off every disabled entry, at any depth, so a menu item shows it disabled whatever the command says.</summary>
    /// <param name="entries">The entries.</param>
    /// <returns>The entries as the menu shows them.</returns>
    private static MenuEntry[] Runnable(IReadOnlyList<MenuEntry> entries)
    {
        var runnable = new MenuEntry[entries.Count];
        for (var i = 0; i < runnable.Length; i++)
        {
            // Only an entry that changes is copied: a disabled one with a command, or one with a submenu.
            var entry = entries[i];
            var keeps = (entry.IsEnabled || entry.Command is null) && entry.Children.Length == 0;
            runnable[i] = keeps
                ? entry
                : entry with { Command = entry.IsEnabled ? entry.Command : null, Children = entry.Children.Length == 0 ? entry.Children : Runnable(entry.Children) };
        }

        return runnable;
    }
}
