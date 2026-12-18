// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using HyperPdfLibrary.Document;

namespace HyperPdf.Core.Measuring;

/// <summary>Reads the drawing scale a page declares in its measure viewport.</summary>
public static class PageScales
{
    /// <summary>Gets the scale a page declares.</summary>
    /// <param name="document">The document.</param>
    /// <param name="pageIndex">The zero-based page.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The scale, or <see langword="null"/> when the page is out of range or declares none.</returns>
    public static MeasureScale? Read(PdfDocument document, int pageIndex, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if ((uint)pageIndex >= (uint)document.PageCount)
        {
            return null;
        }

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
