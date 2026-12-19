// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Documents;

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>The tags' texts found on some pages.</summary>
/// <param name="Pages">The pages read.</param>
/// <param name="Texts">The texts, in the order the pages were read.</param>
[DebuggerDisplay("TagTextsFound: {Texts.Length} texts on {Pages.Length} pages")]
internal sealed record TagTextsFound(int[] Pages, DocumentTagText[] Texts)
{
    /// <summary>Gets the answer when there was nothing to read.</summary>
    internal static TagTextsFound None { get; } = new([], []);
}
