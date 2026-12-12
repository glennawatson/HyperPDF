// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;

namespace HyperPdf.Core.Measuring;

/// <summary>Reads the measurement scale stated on a page.</summary>
public interface IPageScaleSource : IDocumentFeature
{
    /// <summary>Gets the first viewport's scale, if it declares one.</summary>
    /// <param name="pageIndex">The zero-based page index.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The scale, or null if the page does not declare one the viewer can use.</returns>
    MeasureScale? GetScale(int pageIndex, CancellationToken cancellationToken);
}
