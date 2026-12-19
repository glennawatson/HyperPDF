// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>Builds the tree of a document's layers.</summary>
internal static class LayerTree
{
    /// <summary>Builds the entries of a level of the tree.</summary>
    /// <param name="nodes">The file's entries.</param>
    /// <param name="layers">The layers by id.</param>
    /// <param name="onPage">The layers a visible page uses to limit the list to, or <see langword="null"/> to list them all.</param>
    /// <returns>The entries.</returns>
    internal static List<LayerItemViewModel> Build(ReadOnlySpan<DocumentLayerNode> nodes, Dictionary<int, DocumentLayer> layers, HashSet<int>? onPage)
    {
        var result = new List<LayerItemViewModel>(nodes.Length);
        foreach (var node in nodes)
        {
            var children = Build(node.Children, layers, onPage);
            if (node.IsLabel && children.Count > 0)
            {
                result.Add(new(0, node.Name, false, false, string.Empty, [..children]));
            }
            else if (!node.IsLabel && layers.TryGetValue(node.LayerId, out var layer) && (onPage is null || onPage.Contains(layer.Id) || children.Count > 0))
            {
                result.Add(new(layer.Id, layer.Name, layer.IsVisible, layer.IsLocked, LayerText.Note(layer), [..children]));
            }
        }

        return result;
    }
}
