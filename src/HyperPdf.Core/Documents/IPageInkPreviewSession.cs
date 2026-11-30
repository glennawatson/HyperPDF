// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Core.Documents;

/// <summary>Shows ink plates and coverage for a single page.</summary>
public interface IPageInkPreviewSession
{
    /// <summary>Shows one plate or highlights where the combined ink exceeds a limit.</summary>
    /// <param name="plate">The ink to show alone, or null to show combined coverage.</param>
    /// <param name="limit">The coverage limit as a percentage of one full ink.</param>
    /// <param name="cancellationToken">Cancels rendering.</param>
    /// <returns>The result of the proof.</returns>
    Task<PageInkProof> ShowAsync(string? plate, int limit, CancellationToken cancellationToken);
}
