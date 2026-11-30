// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.ViewModels.Preferences;
using HyperPdf.ViewModels.Services;
using HyperPdf.Viewer.Icons;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Extensions;

namespace HyperPdf.Viewer.Chrome.Forms;

/// <summary>Shows the selected word beside its crop from the scan.</summary>
internal static class OcrWordReviewForm
{
    /// <summary>Identifies the correction input.</summary>
    private const int Spelling = 1;

    /// <summary>Identifies the choice to review all words.</summary>
    private const int IncludeAll = 2;

    /// <summary>Identifies the previous-word action.</summary>
    private const int Previous = 3;

    /// <summary>Identifies the next-word action.</summary>
    private const int Next = 4;

    /// <summary>Makes the text review dialog.</summary>
    /// <param name="model">The OCR review.</param>
    /// <param name="image">The surface used for the word preview.</param>
    /// <returns>The dialog request.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static FormRequest For(OcrReviewViewModel model, ReviewImageSurface image) => new(
        UiText.Format("Review Recognised Text on Page {0}", model.PageIndex + 1),
        form => Describe(form, model),
        UiText.Get("Add Reviewed Text"),
        null,
        model.GetChangedObservable().AsSignal(),
        _ => image.Show(model.Preview),
        edits => edits.SubscribeSafe(edit => ApplyEdit(model, edit), ErrorTrace.Write));

    /// <summary>Shows the review controls without moving them as the word changes.</summary>
    /// <param name="form">The dialog's rows.</param>
    /// <param name="model">The current word.</param>
    private static void Describe(FormBuilder form, OcrReviewViewModel model)
    {
        form.Text(UiText.Get("Compare the spelling with the scan. Clear the field to leave out this word."));
        form.Toggle(UiText.Get("Review all words"), model.ShowAll, IncludeAll);
        form.Text(UiText.Format("Word {0} of {1}", model.Position + 1, model.Count));
        form.Text(UiText.Format("Recognised as {0}", model.Original));
        form.Field(UiText.Get("Corrected text"), model.Corrected, Spelling);
        form.Action(ChromeIcon.None, UiText.Get("Previous Word"), model.Position > 0, Previous);
        form.Action(ChromeIcon.None, UiText.Get("Next Word"), model.Position + 1 < model.Count, Next);
    }

    /// <summary>Applies a change to the current word or moves between words.</summary>
    /// <param name="model">The OCR review.</param>
    /// <param name="edit">The chosen action or input.</param>
    private static void ApplyEdit(OcrReviewViewModel model, FormEdit edit)
    {
        switch (edit.Id)
        {
            case Spelling:
                {
                    model.SetText(edit.Text);
                    break;
                }

            case IncludeAll:
                {
                    model.SetShowAll(edit.On);
                    break;
                }

            case Previous:
                {
                    model.Move(-1);
                    break;
                }

            case Next:
                {
                    model.Move(1);
                    break;
                }
        }
    }
}
