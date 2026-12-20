// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Reading;
using ReactiveUI.Binding;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Markup;

/// <summary>The spelling of a text being typed: the words to underline, and the corrections offered for the last one misspelled.</summary>
[DebuggerDisplay("SpellingHelpViewModel: {Misspelled.Length} misspelled")]
public sealed partial class SpellingHelpViewModel : ReactiveObject, IDisposable
{
    /// <summary>The form of the tab, which knows the spell checker and the words kept.</summary>
    private readonly FormsViewModel _forms;

    /// <summary>Writes the text a correction leaves.</summary>
    private readonly Action<string> _write;

    /// <summary>The watch on the text.</summary>
    private readonly IDisposable _watch;

    /// <summary>The misspelled words of the check under way, kept so each letter typed uses the same list.</summary>
    private readonly List<TextRange> _found = [];

    /// <summary>The latest check.</summary>
    private SpellingCheck _check = SpellingCheck.None;

    /// <summary>Initializes a new instance of the <see cref="SpellingHelpViewModel"/> class.</summary>
    /// <param name="forms">The form of the tab.</param>
    /// <param name="text">The text as it is typed, starting with the text now.</param>
    /// <param name="write">Writes the text a correction leaves.</param>
    internal SpellingHelpViewModel(FormsViewModel forms, IObservable<string> text, Action<string> write)
    {
        _forms = forms;
        _write = write;
        _watch = text
            .CombineLatest(forms.WhenChanged(static f => f.KeptWordsVersion), static (typed, _) => typed)
            .SubscribeSafe(Check, ErrorTrace.Write);
    }

    /// <summary>Gets the place of each misspelled word.</summary>
    [Reactive]
    public partial TextRange[] Misspelled { get; private set; } = [];

    /// <summary>Gets what is offered for the last misspelled word: its corrections, then keeping it.</summary>
    [Reactive]
    public partial SpellingChoice[] Choices { get; private set; } = [];

    /// <summary>Gets a value indicating whether anything is offered.</summary>
    [Reactive]
    public partial bool HasChoices { get; private set; }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _watch.Dispose();

    /// <summary>Checks the text and shows what was found.</summary>
    /// <param name="text">The text.</param>
    private void Check(string text)
    {
        var before = _check;
        _check = SpellingChecks.Of(_forms, text, before, _found);
        if (!ReferenceEquals(_check.Misspelled, before.Misspelled))
        {
            Misspelled = _check.Misspelled;
        }

        // The buttons stay as they are while the same word in the same place is misspelled, so they do not flicker with each letter.
        if (_check.Word == before.Word && ReferenceEquals(_check.Suggestions, before.Suggestions))
        {
            return;
        }

        Choices = _check.Word.IsEmpty ? [] : Offered(_check);
        HasChoices = Choices.Length > 0;
    }

    /// <summary>Makes the buttons of a misspelled word.</summary>
    /// <param name="check">The check.</param>
    /// <returns>The buttons.</returns>
    private SpellingChoice[] Offered(SpellingCheck check)
    {
        var choices = new SpellingChoice[check.Suggestions.Length + 1];
        for (var i = 0; i < check.Suggestions.Length; i++)
        {
            choices[i] = new(check.Suggestions[i], new(check.Word, check.Suggestions[i]), ApplyCommand);
        }

        choices[^1] = new(UiText.Format("Keep \"{0}\" as it is", check.Text.Substring(check.Word.Start, check.Word.Length)), new(check.Word, null), ApplyCommand);
        return choices;
    }

    /// <summary>Corrects the word, or keeps it from now on.</summary>
    /// <param name="fix">What to do.</param>
    [ReactiveCommand]
    private void Apply(SpellingFix fix)
    {
        if (fix.Replacement is { } replacement)
        {
            _write(SpellingChecks.Replace(_check.Text, fix.Word, replacement));
            return;
        }

        _forms.IgnoreWord(_check.Text.Substring(fix.Word.Start, fix.Word.Length));
    }
}
