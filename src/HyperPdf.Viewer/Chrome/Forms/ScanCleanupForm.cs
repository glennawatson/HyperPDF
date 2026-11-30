// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.ViewModels.Output;

namespace HyperPdf.Viewer.Chrome.Forms;

/// <summary>Shows the scan settings beside the current preview.</summary>
internal static class ScanCleanupForm
{
    /// <summary>The scan cleanup controls.</summary>
    private static readonly FormSetting<ScanCleanupViewModel>[] Rows =
    [
        FormSettings.Note<ScanCleanupViewModel>("Saves only this page as an image in a new PDF. The new page has no searchable text layer."),
        FormSettings.Field<ScanCleanupViewModel>("Straighten (degrees, −5 to 5)", static m => m.Angle, static (m, text) => m.Angle = text),
        FormSettings.Toggle<ScanCleanupViewModel>("Reduce paper background marks", static m => m.CleanPaper, static (m, on) => m.CleanPaper = on),
        FormSettings.Toggle<ScanCleanupViewModel>("Show original for comparison", static m => m.ShowOriginal, static (m, on) => m.ShowOriginal = on),
        FormSettings.Toggle<ScanCleanupViewModel>("Keep text sharp (up to 300 dpi, larger file)", static m => m.KeepTextSharp, static (m, on) => m.KeepTextSharp = on),
    ];

    /// <summary>Makes the scan cleanup review dialog.</summary>
    /// <param name="model">The preview and settings.</param>
    /// <param name="image">The surface used to show the selected preview.</param>
    /// <returns>The form request.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static FormRequest For(ScanCleanupViewModel model, ReviewImageSurface image) => FormSettings.Window(UiText.Get("Clean Up Scanned Page"), model, Rows) with
    {
        AcceptText = UiText.Get("Save Cleaned Page as PDF…"),
        CanAccept = () => model.IsValid,
        Picture = _ => image.Show(model.ShowOriginal ? model.Original : model.Cleaned),
    };
}
