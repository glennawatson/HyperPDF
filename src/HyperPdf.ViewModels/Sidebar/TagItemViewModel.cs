// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Documents;

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>One tag of the tags tree: what it is, what it holds, and the tags inside it.</summary>
/// <param name="tag">The tag.</param>
/// <param name="text">The start of the tag's text, or <see langword="null"/> while it is not known.</param>
[DebuggerDisplay("TagItemViewModel: {Row}")]
public sealed class TagItemViewModel(DocumentTag tag, string? text)
{
    /// <summary>Gets the tag.</summary>
    public DocumentTag Tag { get; } = tag;

    /// <summary>Gets the tag's object number.</summary>
    public int Id => Tag.Id;

    /// <summary>Gets the line the row shows.</summary>
    public string Row { get; } = TagText.Row(tag, text);

    /// <summary>Gets how a screen reader says the row.</summary>
    public string SpokenName { get; } = TagText.Speak(tag, text);

    /// <summary>Gets the tags inside this one, in reading order.</summary>
    public IReadOnlyList<TagItemViewModel> Children => Inside;

    /// <summary>Gets or sets a value indicating whether the tags inside this one show.</summary>
    public bool IsExpanded { get; set; } = true;

    /// <summary>Gets the tags inside this one, to add to while the tree is made.</summary>
    internal List<TagItemViewModel> Inside { get; } = [];
}
