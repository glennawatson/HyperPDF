// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Annotations;
using HyperPdf.Core.Forms;
using HyperPdf.ViewModels.FormFilling;
using HyperPdf.ViewModels.Markup;
using HyperPdf.ViewModels.Reading;
using HyperPresentation.Core.Input;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>What each key does on the pages, for whatever the reader is doing there: filling in a form, editing, measuring, placing a signature, drawing or reading.</summary>
internal static class PageKeys
{
    /// <summary>Handles a key pressed on the pages.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="key">The key.</param>
    /// <param name="held">The modifiers held.</param>
    /// <returns><see langword="true"/> when it was used, so the view does not scroll with it.</returns>
    internal static bool Handle(DocumentTabViewModel tab, Key key, KeyModifiers held)
    {
        // A focused form field takes Space and Tab before they scroll or leave the pages, and editing takes the copy keys before the menus.
        var used = Form(tab, key, held)
            || Edit(tab, key, held)
            || Scroll(tab, key, held)
            || Place(tab, key, held)
            || Measure(tab.MeasureIfMade, key)
            || Annotate(tab, key, held)
            || PageCaret.Handle(tab, key, held)
            || Choose(tab, key, held);
        if (used)
        {
            tab.RefreshPageMarks();
        }

        return used;
    }

    /// <summary>Starts typing in what is picked, as F2 and Enter do: a text box someone added, or a text of the page while its content is edited.</summary>
    /// <param name="tab">The tab.</param>
    /// <returns><see langword="true"/> when typing started.</returns>
    internal static bool TypeInPicked(DocumentTabViewModel tab) =>
        tab.IsEditingContent
            ? tab.ContentEdit.BeginTextEdit()
            : tab.AnnotationsInUse is { Selected: { Kind: AnnotationKind.TextBox } picked } annotations && annotations.EditText(picked);

    /// <summary>Moves between form fields with Tab, ticks the focused one with Space, opens its choices with Enter, and leaves it with Escape.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="key">The key.</param>
    /// <param name="held">The modifiers held.</param>
    /// <returns><see langword="true"/> when a field used the key.</returns>
    private static bool Form(DocumentTabViewModel tab, Key key, KeyModifiers held)
    {
        if (!IsFormKey(key, held) || tab.Forms is not { HasForm: true } forms)
        {
            return false;
        }

        var focused = forms.Focused;

        // Past the last field nothing is focused, and Tab leaves the pages.
        return key == Key.Tab
            ? (focused is not null || tab.FillAndSignIfMade is { IsActive: true }) && forms.CommitAndMove(held == KeyModifiers.Shift) is not null
            : focused is not null && PressField(forms, focused, key);
    }

    /// <summary>Gets whether form fields use a key.</summary>
    /// <param name="key">The key.</param>
    /// <param name="held">The modifiers held.</param>
    /// <returns><see langword="true"/> when they do.</returns>
    private static bool IsFormKey(Key key, KeyModifiers held) =>
        key is Key.Tab or Key.Space or Key.Enter or Key.Escape && (held & ~KeyModifiers.Shift) == 0;

    /// <summary>Ticks the focused field with Space, opens its choices with Enter, or leaves it with Escape.</summary>
    /// <param name="forms">The form.</param>
    /// <param name="focused">The field.</param>
    /// <param name="key">The key.</param>
    /// <returns><see langword="true"/> when the key was used.</returns>
    private static bool PressField(FormsViewModel forms, FormField focused, Key key) => key switch
    {
        Key.Space => forms.PressFocused(),
        Key.Enter => focused.Kind is FormFieldKind.ComboBox or FormFieldKind.ListBox && forms.Activate(focused),
        _ => forms.ClearFocus(),
    };

    /// <summary>Handles a key while the page's own content is edited: copy, cut, paste and pick all, let go, retype, and move with the arrows.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="key">The key.</param>
    /// <param name="held">The modifiers held.</param>
    /// <returns><see langword="true"/> when it was used.</returns>
    private static bool Edit(DocumentTabViewModel tab, Key key, KeyModifiers held)
    {
        if (!tab.IsEditingContent)
        {
            return false;
        }

        var edit = tab.ContentEdit;
        if (held == KeyModifiers.Control)
        {
            return key switch
            {
                Key.C => edit.CopyPicked(),
                Key.X => edit.CutPicked(),
                Key.V => edit.PasteCopied(tab.CurrentPageIndex),
                Key.A => PickEvery(edit, tab.CurrentPageIndex),
                _ => false,
            };
        }

        if (held == KeyModifiers.None && key is Key.Escape or Key.Enter)
        {
            return key == Key.Escape ? edit.Escape() : edit.BeginTextEdit();
        }

        var step = PageScale.StepOf(key, held);
        return step != default && edit.Selected is not null && edit.MoveSelected(step.X, step.Y);
    }

    /// <summary>Picks every object of a page.</summary>
    /// <param name="edit">The editing.</param>
    /// <param name="page">The page.</param>
    /// <returns><see langword="true"/>, as the key is used.</returns>
    private static bool PickEvery(PageContentEditViewModel edit, int page)
    {
        edit.Track(edit.PickEveryObject(page));
        return true;
    }

    /// <summary>Changes the speed while the pages scroll by themselves, or stops them.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="key">The key.</param>
    /// <param name="held">The modifiers held.</param>
    /// <returns><see langword="true"/> when the key was used.</returns>
    private static bool Scroll(DocumentTabViewModel tab, Key key, KeyModifiers held)
    {
        var tools = tab.PageTools;
        if (!tools.IsAutoScrolling || (held & ~KeyModifiers.Shift) != 0)
        {
            return false;
        }

        switch (key)
        {
            case Key.Up or Key.Plus:
            {
                _ = tools.ChangeAutoScrollSpeed(1);
                return true;
            }

            case Key.Down or Key.Minus:
            {
                _ = tools.ChangeAutoScrollSpeed(-1);
                return true;
            }

            case Key.Escape:
            {
                tools.IsAutoScrolling = false;
                return true;
            }

            default:
            {
                return false;
            }
        }
    }

    /// <summary>Moves, resizes, places or gives up the signature or initials being placed.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="key">The key.</param>
    /// <param name="held">The modifiers held.</param>
    /// <returns><see langword="true"/> when the key was used.</returns>
    private static bool Place(DocumentTabViewModel tab, Key key, KeyModifiers held)
    {
        if (tab.FillAndSignIfMade is not { Placement: not null } placing || (held & ~KeyModifiers.Shift) != 0)
        {
            return false;
        }

        // Enter is used even when placing fails, as the failure is shown as a notice.
        var step = PageScale.StepOf(key, held);
        return step != default ? placing.Move(step.X, step.Y) : key switch
        {
            Key.Plus => placing.Resize(SignatureMarkLayout.ResizeStep),
            Key.Minus => placing.Resize(1 / SignatureMarkLayout.ResizeStep),
            Key.PageDown => placing.MoveToPage(1),
            Key.PageUp => placing.MoveToPage(-1),
            Key.Enter => placing.Commit() || placing.Placement is null,
            Key.Escape => placing.Cancel(),
            _ => false,
        };
    }

    /// <summary>Finishes the measurement with Enter, or clears it with Escape and puts the tool away when there is none.</summary>
    /// <param name="measure">The measuring, or <see langword="null"/>.</param>
    /// <param name="key">The key.</param>
    /// <returns><see langword="true"/> when the key was used.</returns>
    private static bool Measure(MeasureViewModel? measure, Key key)
    {
        if (measure is not { IsOn: true } || key is not (Key.Enter or Key.Escape))
        {
            return false;
        }

        if (key == Key.Enter)
        {
            measure.Finish();
        }
        else if (measure.Page >= 0)
        {
            measure.Clear();
        }
        else
        {
            measure.EndMeasuring();
        }

        return true;
    }

    /// <summary>Finishes, takes back or gives up a polygon, retypes the picked text box, or moves the picked comment with the arrows.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="key">The key.</param>
    /// <param name="held">The modifiers held.</param>
    /// <returns><see langword="true"/> when the key was used.</returns>
    private static bool Annotate(DocumentTabViewModel tab, Key key, KeyModifiers held)
    {
        if (tab.AnnotationsInUse is not { } annotations)
        {
            return false;
        }

        if (held == KeyModifiers.None && (PagePolygons.Handle(annotations, tab.Drawing, key) || (key == Key.Enter && TypeInPicked(tab))))
        {
            return true;
        }

        var step = PageScale.StepOf(key, held);
        if (step == default || annotations.Selected is not { IsMovable: true } picked)
        {
            return false;
        }

        var bounds = picked.Bounds;
        return annotations.Move(picked, bounds with { Left = bounds.Left + step.X, Top = bounds.Top + step.Y }, true);
    }

    /// <summary>Selects all the text with Control and A, and lets go of what is chosen with Escape: a guide or tool first, then the text or comment picked.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="key">The key.</param>
    /// <param name="held">The modifiers held.</param>
    /// <returns><see langword="true"/> when the key was used; Escape with nothing chosen is left to leave the full view.</returns>
    private static bool Choose(DocumentTabViewModel tab, Key key, KeyModifiers held)
    {
        if (key == Key.A && held == KeyModifiers.Control && tab.TryGetDocument() is { } document)
        {
            return PageWords.All(tab.Selection, document);
        }

        if (key != Key.Escape || held != KeyModifiers.None)
        {
            return false;
        }

        if (tab.GuidesIfMade?.CancelGuidePlacement() == true)
        {
            return true;
        }

        if (tab.PageTools.PageTool != PageTool.SelectText)
        {
            tab.PageTools.PageTool = PageTool.SelectText;
            return true;
        }

        return LetGo(tab);
    }

    /// <summary>Lets go of the selected text, the picked comment and its open note, or the annotation tool.</summary>
    /// <param name="tab">The tab.</param>
    /// <returns><see langword="true"/> when anything was chosen.</returns>
    private static bool LetGo(DocumentTabViewModel tab)
    {
        var chosen = tab.Selection.TryGet(out _, out _);
        tab.Selection.Clear();
        if (tab.AnnotationsInUse is not { } annotations)
        {
            return chosen;
        }

        chosen |= annotations.Selected is not null || annotations.HasBubble || annotations.Tool != AnnotationTool.Select;
        annotations.CloseBubble();
        annotations.Deselect();
        annotations.Tool = AnnotationTool.Select;
        return chosen;
    }
}
