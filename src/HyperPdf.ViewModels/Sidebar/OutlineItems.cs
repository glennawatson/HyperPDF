// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>Makes bookmarks, finds them and keeps which of them are open.</summary>
internal static class OutlineItems
{
    /// <summary>Collects the object numbers of the entries that are expanded, so a rebuilt tree can open the same ones.</summary>
    /// <param name="items">The entries.</param>
    /// <param name="expanded">Receives the numbers.</param>
    internal static void CollectExpanded(ReadOnlySpan<OutlineItemViewModel> items, HashSet<int> expanded)
    {
        ArgumentNullException.ThrowIfNull(expanded);
        foreach (var item in items)
        {
            if (item.IsExpanded)
            {
                _ = expanded.Add(item.Id);
            }

            CollectExpanded(item.Children, expanded);
        }
    }

    /// <summary>Expands the entries whose numbers were collected.</summary>
    /// <param name="items">The entries.</param>
    /// <param name="expanded">The numbers of the entries to expand.</param>
    internal static void ApplyExpanded(ReadOnlySpan<OutlineItemViewModel> items, HashSet<int> expanded)
    {
        ArgumentNullException.ThrowIfNull(expanded);
        foreach (var item in items)
        {
            item.IsExpanded = expanded.Contains(item.Id);
            ApplyExpanded(item.Children, expanded);
        }
    }

    /// <summary>Finds an entry by its object number.</summary>
    /// <param name="items">The entries.</param>
    /// <param name="id">The object number.</param>
    /// <returns>The entry, or <see langword="null"/>.</returns>
    internal static OutlineItemViewModel? Find(ReadOnlySpan<OutlineItemViewModel> items, int id)
    {
        if (id <= 0)
        {
            return null;
        }

        foreach (var item in items)
        {
            if (item.Id == id)
            {
                return item;
            }

            if (Find(item.Children, id) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>Converts outline nodes to view models.</summary>
    /// <param name="nodes">The nodes.</param>
    /// <returns>The view models.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static OutlineItemViewModel[] Create(OutlineNode[]? nodes) => Create(nodes, true);

    /// <summary>Converts outline nodes to view models.</summary>
    /// <param name="nodes">The nodes.</param>
    /// <param name="ignoreColours">Whether the colours the document gives the titles are left out.</param>
    /// <returns>The view models.</returns>
    internal static OutlineItemViewModel[] Create(OutlineNode[]? nodes, bool ignoreColours)
    {
        if (nodes is null || nodes.Length == 0)
        {
            return [];
        }

        var items = new OutlineItemViewModel[nodes.Length];
        for (var i = 0; i < items.Length; i++)
        {
            items[i] = new(nodes[i], ignoreColours);
        }

        return items;
    }
}
