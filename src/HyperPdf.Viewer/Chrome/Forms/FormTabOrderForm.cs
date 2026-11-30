// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.ViewModels.FormFilling;
using HyperPdf.ViewModels.Services;
using HyperPdf.Viewer.Icons;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Extensions;

namespace HyperPdf.Viewer.Chrome.Forms;

/// <summary>Lists the numbered fields and lets the author move a selected field.</summary>
internal static class FormTabOrderForm
{
    /// <summary>Identifies the Move Earlier action.</summary>
    private const int Earlier = 0;

    /// <summary>Identifies the Move Later action.</summary>
    private const int Later = 1;

    /// <summary>The first editable field's row identifier.</summary>
    private const int FieldOffset = 2;

    /// <summary>Makes the editor for the current page.</summary>
    /// <param name="model">The tab order being edited.</param>
    /// <returns>The form request.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static FormRequest For(FormTabOrderViewModel model) => new(
        UiText.Format("Form Tab Order on Page {0}", model.PageIndex + 1),
        form => Describe(form, model),
        UiText.Get("Save Tab Order"),
        () => model.Version > 0,
        model.WhenChanged(static m => m.SelectedIndex, static m => m.Version, static (selected, _) => selected).AsSignal(),
        null,
        edits => edits.SubscribeSafe(edit => Edit(model, edit.Id), ErrorTrace.Write));

    /// <summary>Shows the current order and the available moves.</summary>
    /// <param name="form">The form rows.</param>
    /// <param name="model">The current order.</param>
    private static void Describe(FormBuilder form, FormTabOrderViewModel model)
    {
        form.Text(UiText.Get("Select a field, then move it earlier or later. The page shows the same numbers."));
        form.Action(ChromeIcon.None, UiText.Get("Move Earlier"), model.SelectedIndex > 0, Earlier);
        form.Action(ChromeIcon.None, UiText.Get("Move Later"), model.SelectedIndex >= 0 && model.SelectedIndex + 1 < model.Stops.Count, Later);
        for (var i = 0; i < model.Stops.Count; i++)
        {
            var label = UiText.Format(i == model.SelectedIndex ? "{0}. {1} (selected)" : "{0}. {1}", model.Number(i), model.Stops[i].Name);
            form.Action(ChromeIcon.None, label, true, i + FieldOffset);
        }
    }

    /// <summary>Selects or moves one field.</summary>
    /// <param name="model">The editable order.</param>
    /// <param name="id">The position or action chosen.</param>
    private static void Edit(FormTabOrderViewModel model, int id)
    {
        if (id is Earlier or Later)
        {
            model.Move(id == Earlier ? -1 : 1);
        }
        else
        {
            model.Select(id - FieldOffset);
        }
    }
}
