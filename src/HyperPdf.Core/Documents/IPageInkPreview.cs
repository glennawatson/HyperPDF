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

    /// <summary>Creates a preview that can reuse its rendered plates.</summary>
    /// <param name="page">The zero-based page index.</param>
    /// <param name="inks">The process and spot inks on the page.</param>
    /// <returns>The preview for an open dialog.</returns>
    IPageInkPreviewSession Open(int page, string[] inks);
}
