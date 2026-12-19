// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Desktop.Views;
using HyperPdf.ViewModels.FormFilling;
using HyperPdf.ViewModels.Markup;
using HyperPdf.ViewModels.Viewing;
using HyperPresentation.Controls.Elements;
using Microsoft.Extensions.Logging.Abstractions;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Desktop;

/// <summary>Opens the pop-ups over a document's pages: a comment's note and the editor of a form field.</summary>
internal static class PageTabPopups
{
    /// <summary>Shows the pop-ups of a document over its pages while the document is the one shown.</summary>
    /// <param name="tab">The document's view model.</param>
    /// <param name="pages">The pages.</param>
    /// <returns>What ends it.</returns>
    internal static MultipleDisposable Follow(DocumentTabViewModel tab, SheetView pages)
    {
        var selected = tab.WhenChanged(static t => t.IsSelected);
        var note = tab.WhenChanged(static t => t.AnnotationsInUse)
            .SwitchMap(static marks => marks is null ? Signal.Return(false) : marks.WhenChanged(static m => m.HasBubble))
            .CombineLatest(selected, static (open, shown) => open && shown);

        // The form is made by the first click on a field or its first use, so an ordinary document never makes it here.
        var field = tab.WhenChanged(static t => t.FormsIfMade)
            .SwitchMap(static forms => forms is null ? Signal.Return(false) : forms.WhenChanged(static f => f.IsFieldOpen))
            .CombineLatest(selected, static (open, shown) => open && shown);
        return [PagePopup.Follow(note, pages, () => NoteContent(tab)), PagePopup.Follow(field, pages, () => FieldContent(tab))];
    }

    /// <summary>Makes the pop-up of the open note.</summary>
    /// <param name="tab">The document's view model.</param>
    /// <returns>The pop-up.</returns>
    private static PagePopupContent NoteContent(DocumentTabViewModel tab)
    {
        var view = new NoteBubbleView();
        var marks = tab.Annotations;
        return new(view.Content, view.Bind(tab, NullLogger.Instance), () => CloseNote(marks));
    }

    /// <summary>Makes the pop-up of the open form field.</summary>
    /// <param name="tab">The document's view model.</param>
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
}
