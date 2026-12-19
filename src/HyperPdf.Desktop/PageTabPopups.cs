// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Reading;
using HyperPdf.Desktop.Views;
using HyperPdf.ViewModels.FormFilling;
using HyperPdf.ViewModels.Markup;
using HyperPdf.ViewModels.Services;
using HyperPdf.ViewModels.Viewing;
using HyperPresentation.Controls.Elements;
using Microsoft.Extensions.Logging.Abstractions;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Desktop;

/// <summary>Opens the pop-ups over a document's pages: a comment's note, the editor of a form field, and the editors of text on the page.</summary>
internal static class PageTabPopups
{
    /// <summary>Shows the pop-ups of a document over its pages while the document is the one shown.</summary>
    /// <param name="tab">The document's view model.</param>
    /// <param name="pages">The pages.</param>
    /// <returns>What ends it.</returns>
    internal static MultipleDisposable Follow(DocumentTabViewModel tab, SheetView pages)
    {
        // The form and the page editing are made by their first use, so an ordinary document never makes them here.
        var note = tab.WhenChanged(static t => t.AnnotationsInUse)
            .SwitchMap(static marks => marks is null ? Signal.Return<object?>(null) : marks.WhenChanged(static m => m.HasBubble).SelectWith(marks, Open));
        var field = tab.WhenChanged(static t => t.FormsIfMade)
            .SwitchMap(static forms => forms is null
                ? Signal.Return<object?>(null)
                : forms.WhenChanged(static f => f.Editing, static f => f.Choosing, static (editing, choosing) => (object?)editing ?? choosing));
        var typed = tab.WhenChanged(static t => t.AnnotationsInUse)
            .SwitchMap(static marks => marks is null ? Signal.Return<object?>(null) : marks.WhenChanged(static m => m.TextEdit).Select(static edit => (object?)edit));
        var retyped = tab.WhenChanged(static t => t.ContentEditIfMade)
            .SwitchMap(static edit => edit is null ? Signal.Return<object?>(null) : edit.WhenChanged(static e => e.TextEdit).Select(static pick => (object?)pick));
        return
        [
            PagePopup.Follow(WhileShown(tab, note), pages, () => NoteContent(tab)),
            PagePopup.Follow(WhileShown(tab, field), pages, () => FieldContent(tab, pages)),
            PagePopup.Follow(WhileShown(tab, typed), pages, () => TypedTextContent(tab, pages)),
            PagePopup.Follow(WhileShown(tab, retyped), pages, () => RetypedTextContent(tab, pages)),
        ];
    }

    /// <summary>Gets what a pop-up is for, when it is open.</summary>
    /// <param name="subject">What it is for.</param>
    /// <param name="isOpen">Whether it is open.</param>
    /// <returns>The subject, or <see langword="null"/>.</returns>
    private static object? Open(AnnotationsViewModel subject, bool isOpen) => isOpen ? subject : null;

    /// <summary>Keeps a pop-up to the document shown, so one left open comes back with its document.</summary>
    /// <param name="tab">The document's view model.</param>
    /// <param name="subject">What the pop-up is for.</param>
    /// <returns>What it is for while the document is shown.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IObservable<object?> WhileShown(DocumentTabViewModel tab, IObservable<object?> subject) =>
        subject.CombineLatest(tab.WhenChanged(static t => t.IsSelected), static (open, shown) => shown ? open : null);

    /// <summary>Underlines the misspelled words of a field's text.</summary>
    /// <param name="spelling">The spelling of the text.</param>
    /// <param name="field">The field.</param>
    /// <returns>The watch.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IDisposable Underline(SpellingHelpViewModel spelling, TextField field) =>
        spelling.WhenChanged(static s => s.Misspelled).SubscribeSafe(words => field.Underlines = Underlines(words), ErrorTrace.Write);

    /// <summary>Makes the underlines of misspelled words.</summary>
    /// <param name="words">The words' places.</param>
    /// <returns>The underlines.</returns>
    private static TextUnderline[] Underlines(TextRange[] words)
    {
        var lines = new TextUnderline[words.Length];
        for (var i = 0; i < words.Length; i++)
        {
            lines[i] = new(words[i].Start, words[i].Length);
        }

        return lines;
    }

    /// <summary>Makes the pop-up of the open note.</summary>
    /// <param name="tab">The document's view model.</param>
    /// <returns>The pop-up.</returns>
    private static PagePopupContent NoteContent(DocumentTabViewModel tab)
    {
        var view = new NoteBubbleView();
        var marks = tab.Annotations;
        return new(view.Content, view.Bind(tab, NullLogger.Instance), _ => CloseNote(marks), null);
    }

    /// <summary>Makes the pop-up of the open form field, beside the field.</summary>
    /// <param name="tab">The document's view model.</param>
    /// <param name="pages">The pages.</param>
    /// <returns>The pop-up.</returns>
    private static PagePopupContent FieldContent(DocumentTabViewModel tab, SheetView pages)
    {
        var view = new FieldEditView();
        var forms = tab.Forms;
        var field = forms.Editing ?? forms.Choosing;
        return new(
            view.Content,
            new MultipleDisposable { view.Bind(tab, NullLogger.Instance), Underline(forms.Spelling, view.LineText), Underline(forms.Spelling, view.LinesText) },
            reason => CloseField(forms, reason),
            field is null ? null : PagePopup.PlaceOf(pages, field.PageIndex, field.Bounds));
    }

    /// <summary>Makes the editor of a text box being typed on the page, over where its text goes.</summary>
    /// <param name="tab">The document's view model.</param>
    /// <param name="pages">The pages.</param>
    /// <returns>The pop-up.</returns>
    private static PagePopupContent TypedTextContent(DocumentTabViewModel tab, SheetView pages)
    {
        var view = new TypedTextView();
        var marks = tab.Annotations;
        return new(
            view.Content,
            new MultipleDisposable { view.Bind(tab, NullLogger.Instance), Underline(marks.Spelling, view.Editor) },
            reason => CloseTypedText(marks, reason),
            marks.TextEdit is { } edit ? PagePopup.PlaceOf(pages, edit.Page, new(edit.Location.X, edit.Location.Y, edit.WrapWidth, 0)) : null);
    }

    /// <summary>Makes the editor of the page's own text, over the text.</summary>
    /// <param name="tab">The document's view model.</param>
    /// <param name="pages">The pages.</param>
    /// <returns>The pop-up.</returns>
    private static PagePopupContent RetypedTextContent(DocumentTabViewModel tab, SheetView pages)
    {
        var view = new RetypedTextView();
        var editing = tab.ContentEdit;
        return new(
            view.Content,
            new MultipleDisposable { view.Bind(tab, NullLogger.Instance), Underline(editing.Spelling, view.Editor) },
            reason => CloseRetypedText(editing, reason),
            editing.TextEdit is { } picked ? PagePopup.PlaceOf(pages, picked.Page, picked.Object.Bounds) : null);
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

    /// <summary>Keeps what was typed into a field after a press outside its pop-up, and drops it after Escape.</summary>
    /// <param name="forms">The form.</param>
    /// <param name="reason">How the pop-up was closed.</param>
    private static void CloseField(FormsViewModel forms, PopupDismissal reason)
    {
        if (!forms.IsFieldOpen)
        {
            return;
        }

        var command = reason == PopupDismissal.Escape ? forms.AbandonFieldCommand : forms.FinishFieldCommand;
        command.Execute().Subscribe(static _ => { }).Dispose();
    }

    /// <summary>Writes the typed text after a press outside its editor, and drops it after Escape.</summary>
    /// <param name="marks">The comments the text belongs to.</param>
    /// <param name="reason">How the editor was closed.</param>
    private static void CloseTypedText(AnnotationsViewModel marks, PopupDismissal reason)
    {
        var command = reason == PopupDismissal.Escape ? marks.DropTextCommand : marks.FinishTextCommand;
        command.Execute().Subscribe(static _ => { }).Dispose();
    }

    /// <summary>Writes the retyped text after a press outside its editor, and drops it after Escape.</summary>
    /// <param name="editing">The editing of the page's own text.</param>
    /// <param name="reason">How the editor was closed.</param>
    private static void CloseRetypedText(PageContentEditViewModel editing, PopupDismissal reason)
    {
        if (reason == PopupDismissal.Escape)
        {
            editing.CancelText();
            return;
        }

        editing.CommitText();
    }
}
