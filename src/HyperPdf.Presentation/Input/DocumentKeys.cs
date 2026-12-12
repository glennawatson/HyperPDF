// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Annotations;
using HyperPdf.Core.Forms;

namespace HyperPdf.Presentation.Input;

/// <summary>What each key does in the document view, which every render head follows alike.</summary>
public static class DocumentKeys
{
    /// <summary>Handles the keys that change the speed or stop while auto-scrolling.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="key">The key.</param>
    /// <param name="modifiers">The modifiers held.</param>
    /// <returns><see langword="true"/> when the key was used.</returns>
    public static bool HandleAutoScroll(DocumentTabViewModel tab, Key key, KeyModifiers modifiers)
    {
        ArgumentNullException.ThrowIfNull(tab);
        if (!tab.PageTools.IsAutoScrolling || (modifiers & ~KeyModifiers.Shift) != 0)
        {
            return false;
        }

        switch (key)
        {
            case Key.Up or Key.Plus:
            {
                _ = tab.PageTools.ChangeAutoScrollSpeed(1);
                return true;
            }

            case Key.Down or Key.Minus:
            {
                _ = tab.PageTools.ChangeAutoScrollSpeed(-1);
                return true;
            }

            case Key.Escape:
            {
                tab.PageTools.IsAutoScrolling = false;
                return true;
            }

            default:
            {
                return false;
            }
        }
    }

    /// <summary>Handles Enter (finish) and Escape (clear) while measuring.</summary>
    /// <param name="measure">The measurement state.</param>
    /// <param name="key">The key.</param>
    /// <returns><see langword="true"/> when the key was used and the view should redraw.</returns>
    public static bool HandleMeasure(MeasureViewModel measure, Key key)
    {
        ArgumentNullException.ThrowIfNull(measure);
        if (!measure.IsOn)
        {
            return false;
        }

        switch (key)
        {
            case Key.Enter:
            {
                measure.Finish();
                return true;
            }

            case Key.Escape:
            {
                measure.Clear();
                return true;
            }

            default:
            {
                return false;
            }
        }
    }

    /// <summary>Handles the placing keys while a signature or initials mark is being placed.</summary>
    /// <typeparam name="TState">What the move needs, such as the page canvas.</typeparam>
    /// <param name="placing">The tab's Fill &amp; Sign state.</param>
    /// <param name="key">The key.</param>
    /// <param name="modifiers">The modifiers held.</param>
    /// <param name="state">What the move needs.</param>
    /// <param name="move">Moves the mark by a distance on screen, in points.</param>
    /// <returns><see langword="true"/> when the key was used and the view should redraw.</returns>
    public static bool HandlePlacement<TState>(FillAndSignViewModel placing, Key key, KeyModifiers modifiers, TState state, Func<TState, float, float, bool> move)
    {
        ArgumentNullException.ThrowIfNull(placing);
        ArgumentNullException.ThrowIfNull(move);
        if (placing.Placement is null || (modifiers & ~KeyModifiers.Shift) != 0)
        {
            return false;
        }

        var step = ScreenStep.FromArrow(key, modifiers);
        return key switch
        {
            Key.Left or Key.Right or Key.Up or Key.Down => move(state, step.X, step.Y),
            Key.Plus => placing.Resize(SignatureMarkLayout.ResizeStep),
            Key.Minus => placing.Resize(1 / SignatureMarkLayout.ResizeStep),
            Key.PageDown => placing.MoveToPage(1),
            Key.PageUp => placing.MoveToPage(-1),

            // Enter is used even when placing fails, as the failure is shown as a notice.
            Key.Enter => Commit(placing),
            Key.Escape => placing.Cancel(),
            _ => false,
        };
    }

    /// <summary>Handles Tab and Shift+Tab between form fields, Space on the focused box, Enter on a focused list, and Escape.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="key">The key.</param>
    /// <param name="modifiers">The modifiers held.</param>
    /// <returns>What the key did.</returns>
    public static FormKeyResult HandleForm(DocumentTabViewModel tab, Key key, KeyModifiers modifiers)
    {
        ArgumentNullException.ThrowIfNull(tab);
        if (tab.Forms is not { HasForm: true } forms)
        {
            return default;
        }

        var focused = forms.Focused;
        return key switch
        {
            Key.Tab when focused is not null || tab.FillAndSignIfMade is { IsActive: true } => MoveField(tab, forms, (modifiers & KeyModifiers.Shift) != 0),
            Key.Space when focused is not null => Redraw(forms.PressFocused()),
            Key.Enter when focused is { Kind: FormFieldKind.ComboBox or FormFieldKind.ListBox } => new(FormKeyOutcome.OpenChoices, focused),
            Key.Escape when focused is not null => Redraw(forms.ClearFocus()),
            _ => default,
        };
    }

    /// <summary>Goes to the first or last page on Home or End, unless the text cursor owns those keys.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="key">The key.</param>
    /// <returns><see langword="true"/> when the key moved to a page and the view should redraw.</returns>
    public static bool HandleEdgePage(DocumentTabViewModel tab, Key key)
    {
        ArgumentNullException.ThrowIfNull(tab);
        if (tab.IsCaretMode || tab.PageCount <= 0 || key is not (Key.Home or Key.End))
        {
            return false;
        }

        tab.GoToPage(key == Key.Home ? 0 : tab.PageCount - 1);
        return true;
    }

    /// <summary>Edits the picked text box on Enter or F2, as a spreadsheet edits its cell.</summary>
    /// <param name="annotations">The annotation state.</param>
    /// <param name="key">The key.</param>
    /// <param name="modifiers">The modifiers held.</param>
    /// <returns><see langword="true"/> when editing started.</returns>
    public static bool EditPickedText(AnnotationsViewModel annotations, Key key, KeyModifiers modifiers)
    {
        ArgumentNullException.ThrowIfNull(annotations);
        return key is Key.Enter or Key.F2
            && modifiers == KeyModifiers.None
            && annotations.Selected is { Kind: AnnotationKind.TextBox } picked
            && annotations.EditText(picked);
    }

    /// <summary>Removes the picked annotation on Delete.</summary>
    /// <param name="annotations">The annotation state.</param>
    /// <param name="key">The key.</param>
    /// <returns><see langword="true"/> when an annotation was removed.</returns>
    public static bool DeleteSelected(AnnotationsViewModel annotations, Key key)
    {
        ArgumentNullException.ThrowIfNull(annotations);
        if (key != Key.Delete || annotations.Selected is not { } selected)
        {
            return false;
        }

        annotations.Delete(selected);
        return true;
    }

    /// <summary>Handles Enter (finish), Backspace (take back a corner) and Escape (start again) while placing polygon corners.</summary>
    /// <param name="draft">The corners placed so far.</param>
    /// <param name="annotations">The annotation state that receives a finished shape.</param>
    /// <param name="key">The key.</param>
    /// <returns><see langword="true"/> when the key was used and the view should redraw.</returns>
    public static bool HandlePolygon(PolygonDraft draft, AnnotationsViewModel annotations, Key key)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(annotations);
        if (!draft.IsActive)
        {
            return false;
        }

        return key switch
        {
            Key.Enter => draft.Finish(annotations),
            Key.Escape => draft.Cancel(),
            Key.Back => draft.RemoveLast(),
            _ => false,
        };
    }

    /// <summary>Places the signature mark; Enter is used even when placing fails, as the failure is shown as a notice.</summary>
    /// <param name="placing">The tab's Fill &amp; Sign state.</param>
    /// <returns>Always <see langword="true"/>.</returns>
    private static bool Commit(FillAndSignViewModel placing)
    {
        _ = placing.Commit();
        return true;
    }

    /// <summary>Moves the field focus, scrolling the field into view.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="forms">The form state.</param>
    /// <param name="backwards">Whether to move to the previous field.</param>
    /// <returns>A redraw when a field took the focus, and otherwise nothing.</returns>
    private static FormKeyResult MoveField(DocumentTabViewModel tab, FormsViewModel forms, bool backwards)
    {
        if (forms.CommitAndMove(backwards) is not { } field)
        {
            return default;
        }

        tab.NavigateTo(field.PageIndex, field.Bounds, 0);
        return new(FormKeyOutcome.Redraw, null);
    }

    /// <summary>Turns whether a change was made into a redraw or nothing.</summary>
    /// <param name="changed">Whether the key changed the form.</param>
    /// <returns>The result.</returns>
    private static FormKeyResult Redraw(bool changed) => changed ? new(FormKeyOutcome.Redraw, null) : default;
}
