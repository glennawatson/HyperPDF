// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>Makes the tags tree from the tags in reading order, and works out which pages' texts it still needs.</summary>
internal static class TagRows
{
    /// <summary>How many pages either side of the reader have their tags' texts read; the engine keeps each page it reads.</summary>
    private const int PagesNearby = 12;

    /// <summary>Makes a row for each tag, with the tags inside each one under it.</summary>
    /// <param name="tags">The tags in reading order.</param>
    /// <param name="texts">The start of the text of each tag read so far.</param>
    /// <param name="before">The rows before this, whose closed tags stay closed.</param>
    /// <returns>Every row, in reading order.</returns>
    internal static TagItemViewModel[] Create(IReadOnlyList<DocumentTag> tags, Dictionary<int, string> texts, TagItemViewModel[] before)
    {
        var closed = ClosedIn(before);
        var items = new TagItemViewModel[tags.Count];
        var parents = new List<TagItemViewModel>();
        for (var i = 0; i < items.Length; i++)
        {
            var tag = tags[i];
            var item = new TagItemViewModel(tag, texts.GetValueOrDefault(tag.Id)) { IsExpanded = !closed.Contains(tag.Id) };
            items[i] = item;
            var depth = Math.Min(tag.Depth, parents.Count);
            parents.RemoveRange(depth, parents.Count - depth);
            if (depth > 0)
            {
                parents[depth - 1].Inside.Add(item);
            }

            parents.Add(item);
        }

        return items;
    }

    /// <summary>Gets the rows at the top of the tree.</summary>
    /// <param name="items">Every row, in reading order.</param>
    /// <returns>The rows inside no other.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static TagItemViewModel[] TopOf(TagItemViewModel[] items) => Array.FindAll(items, static item => item.Tag.Depth <= 0);

    /// <summary>Gets the pages near the reader that have tags and have not been read.</summary>
    /// <param name="items">Every row.</param>
    /// <param name="current">The page the reader is on.</param>
    /// <param name="read">The pages read so far.</param>
    /// <returns>The pages, the reader's own first.</returns>
    internal static int[] PagesToRead(TagItemViewModel[] items, int current, HashSet<int> read)
    {
        var pages = new HashSet<int>();
        foreach (var item in items)
        {
            var page = item.Tag.PageIndex;
            if (page >= 0 && Math.Abs(page - current) <= PagesNearby && !read.Contains(page))
            {
                _ = pages.Add(page);
            }
        }

        int[] nearest = [.. pages];
        Array.Sort(nearest, (first, second) => Math.Abs(first - current).CompareTo(Math.Abs(second - current)));
        return nearest;
    }

    /// <summary>Gets the tags the reader has closed.</summary>
    /// <param name="items">Every row.</param>
    /// <returns>The tags' object numbers.</returns>
    private static HashSet<int> ClosedIn(TagItemViewModel[] items)
    {
        var closed = new HashSet<int>();
        foreach (var item in items)
        {
            if (!item.IsExpanded)
            {
                _ = closed.Add(item.Id);
            }
        }

        return closed;
    }
}
