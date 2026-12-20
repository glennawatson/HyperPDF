// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdfLibrary.Forms.Detection;

namespace HyperPdf.ViewModels.FormFilling;

/// <summary>Puts the form fields found on a page into words.</summary>
internal static class DetectedFieldText
{
    /// <summary>Describes a candidate for its row.</summary>
    /// <param name="number">The candidate's number, from 1.</param>
    /// <param name="region">The candidate.</param>
    /// <returns>The row's text.</returns>
    internal static string Describe(int number, PdfFormRegion region) => region.Kind switch
    {
        PdfFormRegionKind.Box => UiText.Format("{0}. A box to write in", number),
        PdfFormRegionKind.Comb => UiText.Format("{0}. A row of {1} boxes, one character each", number, region.Cells),
        _ => UiText.Format("{0}. A line to write on", number),
    };
}
