// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Reading;

namespace HyperPdf.ViewModels.Reading;

/// <summary>Counts the items of a list in Focus Mode.</summary>
internal static class FocusLists
{
    /// <summary>Counts the consecutive list items starting at a block.</summary>
    /// <param name="blocks">The page's blocks.</param>
    /// <param name="start">The first item.</param>
    /// <returns>The number of items.</returns>
    internal static int ListLength(ReadOnlySpan<ReadingBlock> blocks, int start)
    {
        var end = start;
        while (end < blocks.Length && blocks[end].Kind == ReadingBlockKind.ListItem)
        {
            end++;
        }

        return end - start;
    }
}
