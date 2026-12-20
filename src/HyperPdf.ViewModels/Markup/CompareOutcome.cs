// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;

namespace HyperPdf.ViewModels.Markup;

/// <summary>The paired page and metadata results of a comparison.</summary>
/// <param name="Pages">The differing pages.</param>
/// <param name="Metadata">The differing document information properties.</param>
internal sealed record CompareOutcome(List<ComparedPage> Pages, DocumentMetadataDifference[] Metadata);
