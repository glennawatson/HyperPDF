// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.ViewModels.FormFilling;
using HyperPdf.ViewModels.Markup;
using HyperPdf.ViewModels.Services;
using HyperPdf.ViewModels.Viewing;
using Microsoft.Extensions.Logging.Abstractions;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Desktop.Views;

/// <summary>
/// Makes the signature state once the tab shown holds a signed document, and opens the pop-ups over the pages: a comment's note
/// and the editor of a form field.
/// </summary>
[DebuggerDisplay("DocumentTabView: {Content.Header}")]
public sealed partial class DocumentTabView
{
    /// <summary>Makes a signed document's signature state.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="count">The number of signatures.</param>
    private static void MakeSignatures(DocumentTabViewModel tab, int count)
    {
        if (count == 0)
        {
            return;
        }

        _ = tab.Signatures;
    }

    /// <summary>Makes the pop-up of the open note.</summary>
    /// <param name="tab">The tab.</param>
    /// <returns>The pop-up.</returns>
    private static PagePopupContent NoteContent(DocumentTabViewModel tab)
    {
        var view = new NoteBubbleView();
        var marks = tab.Annotations;
        return new(view.Content, view.Bind(tab, NullLogger.Instance), () => CloseNote(marks));
    }

    /// <summary>Makes the pop-up of the open form field.</summary>
    /// <param name="tab">The tab.</param>
    /// <returns>The pop-up.</returns>
    private static PagePopupContent FieldContent(DocumentTabViewModel tab)
    {
        var view = new FieldEditView();
        var forms = tab.Forms;
        return new(view.Content, view.Bind(tab, NullLogger.Instance), () => CloseField(forms));
    }

    /// <summary>Puts the note away when its pop-up was closed from outside.</summary>
    /// <param name="marks">The comments whose note is open.</param>
    private static void CloseNote(AnnotationsViewModel marks)
    {
        if (!marks.HasBubble)
        {
            return;
        }

        marks.CloseBubble();
    }

    /// <summary>Keeps what was typed when the field's pop-up was closed from outside.</summary>
    /// <param name="forms">The form.</param>
    private static void CloseField(FormsViewModel forms)
    {
        if (!forms.IsFieldOpen)
        {
            return;
        }

        forms.FinishFieldCommand.Execute().Subscribe(static _ => { }).Dispose();
    }

    /// <summary>Watches the tab for what needs more than a binding: its signatures and the pop-ups over its pages.</summary>
    /// <param name="viewModel">The tab.</param>
    /// <param name="bindings">The view's bindings.</param>
    private partial void OnBound(DocumentTabViewModel viewModel, MultipleDisposable bindings)
    {
        bindings.Add(viewModel.WhenChanged(static tab => tab.SignatureCount).SubscribeSafe(count => MakeSignatures(viewModel, count), ErrorTrace.Write));

        var selected = viewModel.WhenChanged(static tab => tab.IsSelected);
        var note = viewModel.WhenChanged(static tab => tab.AnnotationsInUse)
            .SwitchMap(static marks => marks is null ? Signal.Return(false) : marks.WhenChanged(static m => m.HasBubble))
            .CombineLatest(selected, static (open, shown) => open && shown);
        bindings.Add(PagePopup.Follow(note, Pages, () => NoteContent(viewModel)));

        // The form is made by the first click on a field or its first use, so an ordinary document never makes it here.
        var field = viewModel.WhenChanged(static tab => tab.FormsIfMade)
            .SwitchMap(static forms => forms is null ? Signal.Return(false) : forms.WhenChanged(static f => f.IsFieldOpen))
            .CombineLatest(selected, static (open, shown) => open && shown);
        bindings.Add(PagePopup.Follow(field, Pages, () => FieldContent(viewModel)));
    }
}
