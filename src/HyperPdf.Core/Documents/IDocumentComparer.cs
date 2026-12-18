// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Core.Documents;

/// <summary>Compares the open document against another open document, aligning inserted, deleted and moved pages.</summary>
public interface IDocumentComparer : IDocumentFeature
{
    /// <summary>Compares this document against <paramref name="other"/>.</summary>
    /// <param name="other">The document to compare against.</param>
    /// <param name="cancellationToken">Cancels the comparison.</param>
    /// <returns>The comparison report, or <see langword="null"/> when <paramref name="other"/> is from a different engine.</returns>
    Task<DocumentComparisonReport?> CompareAsync(IDocument other, CancellationToken cancellationToken);
}
