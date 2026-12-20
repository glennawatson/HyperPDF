// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Forms;
using HyperPdfLibrary.Forms.Scripting;

namespace HyperPdf.ViewModels.FormFilling;

/// <summary>Decides which fields can be filled, and in what order.</summary>
internal static class FormFieldRules
{
    /// <summary>Adds the fillable fields of one page in the page's tab order, then any the order does not list.</summary>
    /// <param name="all">The fillable fields so far.</param>
    /// <param name="fields">The fields of the page, in widget order.</param>
    /// <param name="sequence">The widget indexes in tab order; empty when the page names none.</param>
    internal static void AddInTabOrder(List<FormField> all, List<FormField> fields, List<int> sequence)
    {
        var added = new HashSet<int>();
        foreach (var index in sequence)
        {
            var field = fields.Find(candidate => candidate.Index == index);
            if (field is not null && IsFillable(field) && added.Add(index))
            {
                all.Add(field);
            }
        }

        foreach (var field in fields)
        {
            if (IsFillable(field) && added.Add(field.Index))
            {
                all.Add(field);
            }
        }
    }

    /// <summary>Explains why a typed value is refused by its field's keystroke or validate script.</summary>
    /// <param name="scripts">The field's scripts.</param>
    /// <param name="text">The typed value.</param>
    /// <param name="host">The form that sandboxed programs run in.</param>
    /// <returns>The explanation, or <see langword="null"/> when the value is accepted.</returns>
    internal static string? Problem(FieldScripts scripts, string text, IFormScriptHost host)
    {
        if (!FormScriptRuns.Accepts(scripts.Keystroke, text, host, out var refusal))
        {
            return scripts.Keystroke.Function switch
            {
                FormScriptFunction.Date => UiText.Format("Type a date like {0}.", FormScriptEngine.Format(scripts.Keystroke, "2026-03-07")),
                FormScriptFunction.Time => UiText.Format("Type a time like {0}.", FormScriptEngine.Format(scripts.Keystroke, "13:45")),
                FormScriptFunction.Special => UiText.Get("Type the number with the right count of digits."),
                FormScriptFunction.Program => refusal,
                _ => UiText.Get("Type a number."),
            };
        }

        return FormScriptRuns.Validate(scripts.Validate, text, host, out var message) ? null : message;
    }

    /// <summary>Gives a script the form it runs in: the real one when the field has a sandboxed program, otherwise an empty form.</summary>
    /// <param name="host">The real host, or <see langword="null"/>.</param>
    /// <returns>The host to run scripts with.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IFormScriptHost AsHost(FormsScriptHost? host) => host ?? (IFormScriptHost)EmptyFormScriptHost.Instance;

    /// <summary>Ends the actions quietly when the tab or its document closed under them, and fails otherwise.</summary>
    /// <param name="error">The failure.</param>
    /// <returns>A signal giving nothing happened, or failing with the same error.</returns>
    internal static IObservable<FormActionResult> Closed(Exception error) =>
        error is OperationCanceledException or InvalidOperationException ? Signal.Return(FormActionResult.None) : Signal.Throw<FormActionResult>(error);

    /// <summary>Determines whether a field can be moved to with the keyboard and filled in.</summary>
    /// <param name="field">The field.</param>
    /// <returns><see langword="true"/> for fields that are not read-only and that the viewer fills.</returns>
    private static bool IsFillable(FormField field) =>
        !field.IsReadOnly && field.Kind is FormFieldKind.Text or FormFieldKind.CheckBox or FormFieldKind.RadioButton or FormFieldKind
        .ComboBox or FormFieldKind.ListBox or FormFieldKind.PushButton;
}
