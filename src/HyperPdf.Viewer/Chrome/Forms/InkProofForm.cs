// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.ViewModels.Output;

namespace HyperPdf.Viewer.Chrome.Forms;

/// <summary>Shows a greyscale plate or the combined ink above a limit.</summary>
internal static class InkProofForm
{
    /// <summary>Builds the preview settings and picture.</summary>
    /// <param name="model">The view options and result.</param>
    /// <param name="image">The preview surface.</param>
    /// <returns>The form request.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static FormRequest For(InkProofViewModel model, ReviewImageSurface image) => FormSettings.Window(
        UiText.Get("Preview Ink Coverage"),
        model,
        [
            FormSettings.Note<InkProofViewModel>("Estimates ink for text and solid shapes. Images, gradients and annotations are outside this preview."),
            FormSettings.Choice<InkProofViewModel>("Show", model.Views, static m => m.SelectedView, static (m, index) => m.SelectedView = index),
            FormSettings.Field<InkProofViewModel>("Coverage limit (%)", static m => m.Limit, static (m, value) => m.Limit = value).When(static m => m.SelectedView == 0),
            FormSettings.Action<InkProofViewModel>("Update Preview", static m => m.UpdatePreviewCommand),
            FormSettings.Text<InkProofViewModel>(static m => m.Status),
        ]) with { Picture = _ => image.Show(model.Picture), CloseText = UiText.Get("Close") };
}
