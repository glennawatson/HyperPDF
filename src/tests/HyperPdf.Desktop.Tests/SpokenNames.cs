// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPresentation.Controls.Elements;
using HyperPresentation.Core.Accessibility;

namespace HyperPdf.Desktop.Tests;

/// <summary>Looks at a window as a screen reader does.</summary>
internal static class SpokenNames
{
    /// <summary>Lists the controls on the screen that take the keyboard and have no name to speak.</summary>
    /// <param name="host">The window.</param>
    /// <returns>The name code gives each, or its role.</returns>
    internal static List<string> Missing(ElementHost host)
    {
        using var tree = ElementAccessibility.Attach(host);
        List<string> missing = [];
        Visit(tree, tree.RootId, node =>
        {
            if ((node.States & AccessibleStates.Focusable) != 0 && string.IsNullOrWhiteSpace(node.Name))
            {
                missing.Add(node.Identifier.Length > 0 ? node.Identifier : node.Role.ToString());
            }
        });
        return missing;
    }

    /// <summary>Lists the landmarks on the screen, each as its kind and name.</summary>
    /// <param name="host">The window.</param>
    /// <returns>The landmarks, in reading order.</returns>
    internal static List<string> Landmarks(ElementHost host)
    {
        using var tree = ElementAccessibility.Attach(host);
        List<string> found = [];
        Visit(tree, tree.RootId, node =>
        {
            if (node.LandmarkType.Length > 0)
            {
                found.Add($"{node.LandmarkType}: {node.Name}");
            }
        });
        return found;
    }

    /// <summary>Visits an element and all in it, in reading order.</summary>
    /// <param name="tree">The tree.</param>
    /// <param name="id">The element.</param>
    /// <param name="look">Takes each element.</param>
    private static void Visit(ElementAccessibility tree, int id, Action<AccessibleNode> look)
    {
        if (tree.Get(id) is not { } node)
        {
            return;
        }

        look(node);
        foreach (var child in node.Children)
        {
            Visit(tree, child, look);
        }
    }
}
