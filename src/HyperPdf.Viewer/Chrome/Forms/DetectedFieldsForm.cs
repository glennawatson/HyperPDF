// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Forms.Detection;
using HyperPdf.ViewModels.FormFilling;
using HyperPdf.ViewModels.Services;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Extensions;

namespace HyperPdf.Viewer.Chrome.Forms;

/// <summary>Offers blank areas for the author to add as form fields.</summary>
internal static class DetectedFieldsForm
{
    /// <summary>Makes the review dialog.</summary>
    /// <param name="model">The suggested fields.</param>
    /// <returns>The form request.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static FormRequest For(DetectedFormFieldsViewModel model) => new(
        UiText.Format("Possible Fields on Page {0}", model.PageIndex + 1),
        form => Describe(form, model),
        UiText.Get("Add Selected Fields"),
        () => model.SelectedCount > 0,
        model.WhenChanged(static m => m.SelectedCount).AsSignal(),
        null,
        edits => edits.SubscribeSafe(
            edit =>
            {
                if (edit.Id == model.Regions.Count)
                {
                    model.SetAll(edit.On);
                }
                else
                {
                    model.SetSelected(edit.Id, edit.On);
                }
            },
            ErrorTrace.Write));

    /// <summary>Describes each region and whether it will become a field.</summary>
    /// <param name="form">The dialog's rows.</param>
    /// <param name="model">The editable selection.</param>
    private static void Describe(FormBuilder form, DetectedFormFieldsViewModel model)
    {
        form.Text(UiText.Get("Tick the blank areas that should become fillable fields."));
        form.Text(UiText.Format("{0} of {1} selected", model.SelectedCount, model.Regions.Count));
        form.Toggle(UiText.Get("Select all suggested fields"), model.SelectedCount == model.Regions.Count, model.Regions.Count);
        for (var i = 0; i < model.Regions.Count; i++)
        {
            var region = model.Regions[i];
            var kind = region.Kind switch
            {
                FormRegionKind.Comb => UiText.Format("{0} character boxes", region.Cells),
                FormRegionKind.Box => UiText.Get("Text box"),
                _ => UiText.Get("Write-in line"),
            };
            var label = UiText.Format("{0}. {1} at {2:0} pt from the left, {3:0} pt from the top", model.Number(i), kind, region.Bounds.Left, region.Bounds.Top);
            form.Toggle(label, model.IsSelected(i), i);
        }
    }
}
