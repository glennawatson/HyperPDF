// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Forms;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.FormFilling;

/// <summary>The field editor: the text field being typed in, or the combo or list box whose choices are shown.</summary>
public sealed partial class FormsViewModel
{
    /// <summary>Gets the combo or list box whose choices are shown, or <see langword="null"/>.</summary>
    [Reactive]
    public partial FormField? Choosing { get; private set; }

    /// <summary>Gets the choices of the combo or list box shown.</summary>
    [Reactive]
    public partial FieldChoiceItem[] Choices { get; private set; } = [];

    /// <summary>Gets or sets the choice marked in the list.</summary>
    [Reactive]
    public partial FieldChoiceItem? MarkedChoice { get; set; }

    /// <summary>Gets a value indicating whether a field's editor or choices are open.</summary>
    [Reactive]
    public partial bool IsFieldOpen { get; private set; }

    /// <summary>Gets a value indicating whether the field being typed in takes one line.</summary>
    [Reactive]
    public partial bool TypesOneLine { get; private set; }

    /// <summary>Gets a value indicating whether the field being typed in takes several lines.</summary>
    [Reactive]
    public partial bool TypesLines { get; private set; }

    /// <summary>Gets a value indicating whether the choices of a box are shown.</summary>
    [Reactive]
    public partial bool ShowsChoices { get; private set; }

    /// <summary>Keeps what the editor shows in step with the field being typed in or chosen for.</summary>
    /// <returns>The watch.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IDisposable FollowOpenField() =>
        this.WhenChanged(static f => f.Editing, static f => f.Choosing, static (editing, choosing) => new OpenField(editing, choosing))
            .SubscribeSafe(Show, ErrorTrace.Write);

    /// <summary>Shows the editor for what is open.</summary>
    /// <param name="open">The fields.</param>
    private void Show(OpenField open)
    {
        TypesOneLine = open.Editing is { IsMultiline: false };
        TypesLines = open.Editing is { IsMultiline: true };
        ShowsChoices = open.Choosing is not null;
        IsFieldOpen = open.Editing is not null || open.Choosing is not null;
    }

    /// <summary>Shows the choices of a combo or list box.</summary>
    /// <param name="box">The field.</param>
    private void ShowChoices(FormField box)
    {
        Commit();
        var choices = new FieldChoiceItem[box.Options.Length];
        for (var i = 0; i < choices.Length; i++)
        {
            choices[i] = new(i, box.Options[i]);
        }

        Choices = choices;
        MarkedChoice = (uint)box.SelectedOption < (uint)choices.Length ? choices[box.SelectedOption] : null;
        Choosing = box;
    }

    /// <summary>Takes the marked choice and closes the list.</summary>
    [ReactiveCommand]
    private void TakeChoice()
    {
        if (Choosing is not { } box || MarkedChoice is not { } choice)
        {
            return;
        }

        Choosing = null;
        Choose(box, choice.Index);
    }

    /// <summary>Takes what was typed or marked and closes the editor.</summary>
    [ReactiveCommand]
    private void FinishField()
    {
        TakeChoice();
        Choosing = null;
        Commit();
    }

    /// <summary>Closes the editor or the list without changing the field.</summary>
    [ReactiveCommand]
    private void AbandonField()
    {
        Choosing = null;
        Cancel();
    }

    /// <summary>Writes the typed text into its field and moves to the next field, as Tab does.</summary>
    [ReactiveCommand]
    private void NextField()
    {
        Choosing = null;
        _ = CommitAndMove(false);
    }

    /// <summary>The fields the editor is open on.</summary>
    /// <param name="Editing">The text field, or <see langword="null"/>.</param>
    /// <param name="Choosing">The box, or <see langword="null"/>.</param>
    private readonly record struct OpenField(FormField? Editing, FormField? Choosing);
}
