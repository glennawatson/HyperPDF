// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Core.Documents;

/// <summary>Reads ink names and previews the ink used by solid page content.</summary>
public interface IPageInkPreview : IDocumentFeature
{
    /// <summary>Reads the process and spot inks that can be previewed.</summary>
    /// <param name="page">The zero-based page index.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The ink names.</returns>
    Task<string[]> ReadInksAsync(int page, CancellationToken cancellationToken);

    /// <summary>Shows one plate or highlights where the combined ink exceeds a limit.</summary>
    /// <param name="page">The zero-based page index.</param>
    /// <param name="inks">The ink names to include when adding up the plates.</param>
    /// <param name="plate">The ink to show alone, or null to show combined coverage.</param>
    /// <param name="limit">The coverage limit as a percentage of one full ink.</param>
    /// <param name="cancellationToken">Cancels rendering.</param>
    /// <returns>The result of the proof.</returns>
    Task<PageInkProof> ShowAsync(int page, string[] inks, string? plate, int limit, CancellationToken cancellationToken);
}
