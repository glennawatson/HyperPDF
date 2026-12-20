// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>Builds the tree of a document's parts.</summary>
internal static class DocumentPartTree
{
    /// <summary>Builds the entries of a level of the parts tree.</summary>
    /// <param name="parts">The document's parts.</param>
    /// <returns>The entries.</returns>
    internal static List<PartItemViewModel> Build(ReadOnlySpan<DocumentPart> parts)
    {
        var result = new List<PartItemViewModel>(parts.Length);
        foreach (var part in parts)
        {
            result.Add(new(part, [..Build(part.Children)]));
        }

        return result;
    }
}
