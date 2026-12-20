// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>Names the choices of a tag's settings.</summary>
internal static class TagChoices
{
    /// <summary>Gets the choice that shows a list's numbering.</summary>
    /// <param name="list">The list.</param>
    /// <returns>The numbering name, or the not-set choice when it has none.</returns>
    internal static string NumberingName(DocumentTag list) => list.ListNumbering.Length == 0 ? TagsViewModel.NotSet : list.ListNumbering;

    /// <summary>Gets the choice that shows a tag's placement.</summary>
    /// <param name="tag">The tag.</param>
    /// <returns>The placement name, or the not-set choice when it has none.</returns>
    internal static string PlacementName(DocumentTag tag) => tag.Placement.Length == 0 ? TagsViewModel.NotSet : tag.Placement;

    /// <summary>Gets a text, treating a missing one as empty.</summary>
    /// <param name="value">The text, or <see langword="null"/>.</param>
    /// <returns>The text, or an empty string.</returns>
    internal static string Text(string? value) => value ?? string.Empty;

    /// <summary>Adds a change when the form text differs from the tag's.</summary>
    /// <param name="changes">The changes so far.</param>
    /// <param name="field">The text.</param>
    /// <param name="current">The tag's text.</param>
    /// <param name="typed">The form's text.</param>
    internal static void Add(List<TagTextChange> changes, DocumentTagField field, string? current, string typed)
    {
        var trimmed = typed.Trim();
        if (!string.Equals(Text(current), trimmed, StringComparison.Ordinal))
        {
            changes.Add(new(field, trimmed));
        }
    }
}
