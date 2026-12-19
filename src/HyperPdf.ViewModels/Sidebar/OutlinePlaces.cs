// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>Finds where a bookmark is in the tree.</summary>
internal static class OutlinePlaces
{
    /// <summary>Finds an entry's place among its siblings.</summary>
    /// <param name="items">The entries at one level.</param>
    /// <param name="parentId">The object number of the level's parent; 0 for the top level.</param>
    /// <param name="parentParentId">The object number of the parent's parent.</param>
    /// <param name="parentIndex">The parent's position among its siblings.</param>
    /// <param name="id">The entry's object number.</param>
    /// <returns>The place, or <see langword="null"/> when the entry is not in the tree.</returns>
    internal static OutlinePlace? Locate(ReadOnlySpan<OutlineItemViewModel> items, int parentId, int parentParentId, int parentIndex, int id)
    {
        for (var i = 0; i < items.Length; i++)
        {
            if (items[i].Id == id)
            {
                return new(parentId, parentParentId, parentIndex, i, items.Length, i > 0 ? items[i - 1].Id : 0);
            }

            if (Locate(items[i].Children, items[i].Id, parentId, i, id) is { } found)
            {
                return found;
            }
        }

        return null;
    }
}
