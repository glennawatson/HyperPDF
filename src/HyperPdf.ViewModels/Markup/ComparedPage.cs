// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;

namespace HyperPdf.ViewModels.Markup;

/// <summary>How one page differs between the open document and another document.</summary>
/// <param name="Page">The zero based page.</param>
/// <param name="Added">The number of words the other document has that this one does not.</param>
/// <param name="Removed">The number of words this document has that the other one does not.</param>
[DebuggerDisplay("ComparedPage: page {Page + 1}, +{Added} -{Removed}")]
public sealed record ComparedPage(int Page, int Added, int Removed)
{
    /// <summary>Gets the share of the page that looks different between the two documents, from 0 to 1.</summary>
    public double LookChange { get; init; }

    /// <summary>Gets how the page changed between the two documents.</summary>
    public DocumentPageChangeKind Kind { get; init; }

    /// <summary>Gets the paired zero based page index in the other document, or -1 when there is none.</summary>
    public int OtherPage { get; init; } = -1;

    /// <summary>Gets a value indicating whether the page's rotation changed.</summary>
    public bool RotationChanged { get; init; }

    /// <summary>Gets the page regions where rendered pixels differ.</summary>
    public IReadOnlyList<PageRect> ChangedRegions { get; init; } = [];
}
