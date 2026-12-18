// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Core.Documents;

/// <summary>An entry in the document outline (bookmarks).</summary>
/// <param name="Title">The display title.</param>
/// <param name="Target">The navigation target.</param>
/// <param name="Children">The child entries.</param>
/// <param name="IsOpen">Whether the document requests the entry be expanded.</param>
[DebuggerDisplay("OutlineNode: {Title}")]
public sealed record OutlineNode(string Title, LinkTarget Target, OutlineNode[] Children, bool IsOpen)
{
    /// <summary>Gets the entry's object number in the file, which the library's outline editing takes to name the entry; 0 when the entry cannot be edited.</summary>
    public int Id { get; init; }

    /// <summary>Gets how the document asks for the title to look, or <see langword="null"/> when the entry sets no colour or style.</summary>
    public OutlineStyle? Style { get; init; }
}
