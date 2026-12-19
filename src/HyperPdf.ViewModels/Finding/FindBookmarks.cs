// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;

namespace HyperPdf.ViewModels.Finding;

/// <summary>Walks a document's bookmarks for a search.</summary>
internal static class FindBookmarks
{
    /// <summary>Queues outline entries in document order.</summary>
    /// <param name="pending">The entries left to visit.</param>
    /// <param name="nodes">The sibling entries.</param>
    internal static void PushBookmarks(Stack<OutlineNode> pending, OutlineNode[] nodes)
    {
        for (var i = nodes.Length - 1; i >= 0; i--)
        {
            pending.Push(nodes[i]);
        }
    }
}
