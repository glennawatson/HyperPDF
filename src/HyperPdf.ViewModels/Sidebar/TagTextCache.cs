// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>The tags' texts read so far from one document.</summary>
/// <param name="Texts">The start of each tag's text, by the tag's object number.</param>
/// <param name="PagesRead">The pages read since the document last changed.</param>
[DebuggerDisplay("TagTextCache: {Texts.Count} texts from {PagesRead.Count} pages")]
internal sealed record TagTextCache(Dictionary<int, string> Texts, HashSet<int> PagesRead)
{
    /// <summary>Initializes a new instance of the <see cref="TagTextCache"/> class with nothing read.</summary>
    internal TagTextCache()
        : this([], [])
    {
    }
}
