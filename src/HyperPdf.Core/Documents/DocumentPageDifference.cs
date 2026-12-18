// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Geometry;

namespace HyperPdf.Core.Documents;

/// <summary>How one page differs between the open document and another document.</summary>
/// <param name="Page">The zero based page index to navigate to.</param>
/// <param name="BeforePage">The zero based page index in the open document, or -1 when inserted.</param>
/// <param name="AfterPage">The zero based page index in the other document, or -1 when deleted.</param>
/// <param name="Kind">How the page changed.</param>
/// <param name="WordsAdded">The number of words added in the other document.</param>
/// <param name="WordsRemoved">The number of words removed from the open document.</param>
[DebuggerDisplay("DocumentPageDifference: page {Page + 1} ({Kind}), +{WordsAdded} -{WordsRemoved}")]
public sealed record DocumentPageDifference(int Page, int BeforePage, int AfterPage, DocumentPageChangeKind Kind, int WordsAdded, int WordsRemoved)
{
    /// <summary>Gets the share of the page's pixels that differ, from 0 to 1.</summary>
    public double LookChange { get; init; }

    /// <summary>Gets a value indicating whether the page's rotation changed.</summary>
    public bool RotationChanged { get; init; }

    /// <summary>Gets the regions on the page where rendered pixels differ, in points from the top-left corner.</summary>
    public IReadOnlyList<PageRect> ChangedRegions { get; init; } = [];
}
