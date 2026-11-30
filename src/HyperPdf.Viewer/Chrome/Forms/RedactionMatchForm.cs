// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.ViewModels.Finding;
using HyperPdf.ViewModels.Services;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Extensions;

namespace HyperPdf.Viewer.Chrome.Forms;

/// <summary>Shows the matches and which of them will be marked.</summary>
internal static class RedactionMatchForm
{
    /// <summary>Makes the dialog with one checkbox per match.</summary>
    /// <param name="model">The editable selection.</param>
    /// <returns>The form request.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static FormRequest For(RedactionMatchesViewModel model) => new(
        UiText.Get("Mark Search Matches for Redaction"),
        form => Describe(form, model),
        UiText.Get("Mark Selected Text"),
        () => model.SelectedCount > 0,
        model.WhenChanged(static m => m.SelectedCount).AsSignal(),
        null,
        edits => edits.SubscribeSafe(
            edit =>
            {
                if (edit.Id == model.Matches.Count)
                {
                    model.SetAll(edit.On);
                }
                else
                {
                    model.SetSelected(edit.Id, edit.On);
                }
            },
            ErrorTrace.Write));

    /// <summary>Shows options in search order and keeps the number selected visible.</summary>
    /// <param name="form">The dialog's rows.</param>
    /// <param name="model">The current selection.</param>
    private static void Describe(FormBuilder form, RedactionMatchesViewModel model)
    {
        form.Text(UiText.Get("Tick the matches to mark. Apply Redactions is a separate step."));
        form.Text(UiText.Format("{0} of {1} selected", model.SelectedCount, model.Matches.Count));
        form.Toggle(UiText.Get("Select all matches"), model.SelectedCount == model.Matches.Count, model.Matches.Count);
        for (var i = 0; i < model.Matches.Count; i++)
        {
            form.Toggle(model.Matches[i].Caption, model.IsSelected(i), i);
        }
    }
}
