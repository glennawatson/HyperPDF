// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Core.Navigation;

/// <summary>Moves places between the back and forward stacks.</summary>
internal static class NavigationStacks
{
    /// <summary>The maximum number of remembered positions in each direction.</summary>
    private const int MaxEntries = 100;

    /// <summary>Moves from one stack to the other.</summary>
    /// <param name="from">The stack to pop.</param>
    /// <param name="to">The stack to push the current position onto.</param>
    /// <param name="current">The current position.</param>
    /// <param name="target">The popped position.</param>
    /// <returns><see langword="true"/> when an entry was popped.</returns>
    internal static bool TryMove(List<DocumentPosition> from, List<DocumentPosition> to, in DocumentPosition current, out DocumentPosition target)
    {
        if (from.Count == 0)
        {
            target = current;
            return false;
        }

        target = from[^1];
        from.RemoveAt(from.Count - 1);
        Add(to, current);
        return true;
    }

    /// <summary>Appends an entry, discarding the oldest when full.</summary>
    /// <param name="list">The stack.</param>
    /// <param name="position">The position.</param>
    internal static void Add(List<DocumentPosition> list, in DocumentPosition position)
    {
        if (list.Count >= MaxEntries)
        {
            list.RemoveAt(0);
        }

        list.Add(position);
    }
}
