// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Measuring;
using HyperPdfLibrary.Document;

namespace HyperPdf.Engine;

/// <summary>Adapts the library's viewport scale for the measuring tool.</summary>
/// <param name="owner">The open document.</param>
internal sealed class HyperPdfPageScaleSourceService(HyperPdfDocument owner) : IPageScaleSource
{
    /// <inheritdoc/>
    public IDocument Document => owner;

    /// <inheritdoc/>
    public MeasureScale? GetScale(int pageIndex, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var access = HyperPdfNavigation.EnterPageRead(owner);
        if (owner.IsDisposed || (uint)pageIndex >= (uint)owner.Document.PageCount)
        {
            return null;
        }

        var document = owner.Document;
        var viewports = PdfDocumentMeasure.GetViewports(document, PdfDocumentPages.GetPage(document, pageIndex));
        cancellationToken.ThrowIfCancellationRequested();
        if (viewports is not [{ Measure: { } measure }, ..])
        {
            return null;
        }

        if (MeasureScale.TryParse(measure.Ratio, out var scale))
        {
            return scale;
        }

        return measure.X is [{ Conversion: > 0 } format, ..]
            && MeasureScale.TryParse(string.Create(CultureInfo.InvariantCulture, $"1 pt = {format.Conversion} {format.Unit}"), out scale)
            ? scale
            : null;
    }
}
