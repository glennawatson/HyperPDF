// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Core.Documents;

/// <summary>The page and document-information differences between two documents.</summary>
/// <param name="Pages">The pages that differ.</param>
/// <param name="Metadata">The document information properties that differ.</param>
[DebuggerDisplay("DocumentComparisonReport: {Pages.Count} pages, {Metadata.Count} metadata")]
public sealed record DocumentComparisonReport(IReadOnlyList<DocumentPageDifference> Pages, IReadOnlyList<DocumentMetadataDifference> Metadata);
