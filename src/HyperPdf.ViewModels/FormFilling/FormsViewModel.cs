// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Input;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Forms;
using HyperPdf.Core.Geometry;
using HyperPdf.Core.Reading;
using HyperPdf.Core.Spelling;
using HyperPdf.ViewModels.Dialogs;
using HyperPdfLibrary.Forms.Scripting;
using HyperPresentation.Core.Reactive;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.FormFilling;

/// <summary>
/// Form filling for one tab. Text fields open an editor placed over the field; check boxes and radio buttons toggle on
/// click; choices are picked from a menu. Every change goes to the document straight away.
/// </summary>
[DebuggerDisplay("FormsViewModel: Editing {Editing}")]
public sealed partial class FormsViewModel : ReactiveObject, IDisposable, ILocalisationChildren
{
    /// <summary>The most passes of recalculation, so fields that depend on each other in a loop still settle.</summary>
    private const int MaxCalculationPasses = 8;

    /// <summary>The owning tab.</summary>
    private readonly DocumentTabViewModel _owner;

    /// <summary>Runs the close actions of the page that stops being the current page and the open actions of the one that becomes it, until the tab closes.</summary>
    private readonly IDisposable _pageTurns;

    /// <summary>Keeps the field editor in step with the field open.</summary>
    private readonly IDisposable _openField;

    /// <summary>Fields read for hit testing, reused.</summary>
    private readonly List<FormField> _scratch = [];

    /// <summary>The fields read for hit testing, by page, valid for <see cref="_cachedVersion"/> of <see cref="_cachedFiller"/>.</summary>
    private readonly Dictionary<int, FormField[]> _fieldsByPage = [];

    /// <summary>The page actions that have not run yet, in the order the pages turned; used on the UI thread only.</summary>
    private readonly Queue<PageTurn> _pendingTurns = [];

    /// <summary>The names of the fields a script made read-only; the document itself is not changed.</summary>
    private readonly HashSet<string> _scriptReadOnly = [with(StringComparer.Ordinal)];

    /// <summary>The page whose open actions ran last, so the next turn can close it; used on the UI thread only.</summary>
    private int _shownPage;

    /// <summary>The fields' scripts by name, read on first use.</summary>
    private Dictionary<string, FieldScripts>? _scripts;

    /// <summary>The fields with a calculation, in page order, read on first use.</summary>
    private List<FieldScripts>? _calculated;

    /// <summary>The filler the kept fields were read from.</summary>
    private IFormFiller? _cachedFiller;

    /// <summary>The tab content version the kept fields were read at.</summary>
    private int _cachedVersion = -1;

    /// <summary>The words the reader chose to keep, read on first use.</summary>
    private HashSet<string>? _keptWords;

    /// <summary>Initializes a new instance of the <see cref="FormsViewModel"/> class.</summary>
    /// <param name="owner">The owning tab.</param>
    public FormsViewModel(DocumentTabViewModel owner)
    {
        _owner = owner;
        _shownPage = owner.CurrentPageIndex;

        // The page that stops being the current page runs its close actions, then the page that becomes it runs its open
        // actions. A page that turns while the actions of an earlier turn still run waits its place in the queue instead
        // of being skipped: it is queued first, and the running command drains the queue.
        _openField = FollowOpenField();
        _pageTurns = owner.WhenChanged(static tab => tab.CurrentPageIndex)
            .Skip(1)
            .WhereWith(this, static (forms, page) => forms.QueueTurn(page))
            .InvokeCommand(this, static forms => forms.PageTurnedCommand);
    }

    /// <summary>Gets the latest change filling in the form made to a page; the tab redraws the page it names.</summary>
    [Reactive]
    public partial PageChange LastPageChange { get; private set; }

    /// <summary>Gets a value indicating whether the document has a fillable form.</summary>
    public bool HasForm => Filler?.HasForm == true;

    /// <summary>
    /// Gets the question asked before a form's Import Data action loads a file, naming the file the form asked for;
    /// <see langword="true"/> out to go on.
    /// </summary>
    public Interaction<ConfirmRequest, bool> ConfirmImportInteraction { get; } = new();

    /// <summary>
    /// Gets the file chooser for a form's Import Data action: the file name the form asked for in, the path the reader
    /// chose out, or <see langword="null"/> to cancel. The form never picks the file.
    /// </summary>
    public Interaction<string, string?> ChooseImportFileInteraction { get; } = new();

    /// <summary>Gets the text field being edited, or <see langword="null"/>.</summary>
    [Reactive]
    public partial FormField? Editing { get; private set; }

    /// <summary>Gets the field with the keyboard focus, from Tab and Shift+Tab, or <see langword="null"/>.</summary>
    [Reactive]
    public partial FormField? Focused { get; private set; }

    /// <summary>Gets or sets the text in the open editor.</summary>
    [Reactive]
    public partial string EditText { get; set; } = string.Empty;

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

    /// <summary>Gets a number that changes whenever the words kept as spelled change, so marks are found again.</summary>
    [Reactive]
    public partial int KeptWordsVersion { get; private set; }

    /// <summary>Gets a value indicating whether typed text is checked: the reader wants it and a dictionary was found.</summary>
    public bool ChecksSpelling => _owner.Services.Settings.CheckSpelling && _owner.Services.SpellChecker.IsAvailable;

    /// <summary>Gets the document's form filler, or <see langword="null"/>.</summary>
    private IFormFiller? Filler => _owner.Notices.InteractionBlocked ? null : DocumentFeature<IFormFiller>.Get(_owner.TryGetDocument());

    /// <summary>
    /// Gets the document's form actions, or <see langword="null"/>. A document whose requirements stop its processing
    /// (ISO 32000-2 §12.11.6) has no actions, no buttons and no form filling.
    /// </summary>
    private IFormActions? Actions => _owner.Notices.InteractionBlocked ? null : DocumentFeature<IFormActions>.Get(_owner.TryGetDocument());

    /// <summary>Finds the fillable field under a point.</summary>
    /// <param name="page">The page.</param>
    /// <param name="point">The point in page space.</param>
    /// <returns>The field, or <see langword="null"/>.</returns>
    public FormField? HitTest(int page, PagePoint point)
    {
        if (Filler is not { HasForm: true } filler)
        {
            return null;
        }

        foreach (var field in FieldsOn(filler, page))
        {
            // The bounds test is the cheap one and rejects almost every field, so the name is only hashed for a field under the point.
            if (field.Bounds.Contains(point) && !field.IsReadOnly && field.Kind != FormFieldKind.Unknown && !_scriptReadOnly.Contains(field.Name))
            {
                return field;
            }
        }

        return null;
    }

    /// <summary>Acts on a click on a field: edit text, toggle a box or radio button, or show a box's choices.</summary>
    /// <param name="field">The field.</param>
    /// <returns><see langword="true"/> when handled here.</returns>
    public bool Activate(FormField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        Focused = field;
        switch (field.Kind)
        {
            case FormFieldKind.Text:
                {
                    Commit();
                    EditText = field.Value;
                    Editing = field;
                    return true;
                }

            case FormFieldKind.CheckBox:
                {
                    Refresh(field, Filler?.SetChecked(field.PageIndex, field.Index, !field.IsChecked) == true);
                    Recalculate();
                    return true;
                }

            case FormFieldKind.RadioButton:
                {
                    Refresh(field, Filler?.SetChecked(field.PageIndex, field.Index, true) == true);
                    Recalculate();
                    return true;
                }

            case FormFieldKind.PushButton:
                {
                    return StartButton(field);
                }

            case FormFieldKind.ComboBox or FormFieldKind.ListBox:
                {
                    ShowChoices(field);
                    return true;
                }

            default:
                {
                    return false;
                }
        }
    }

    /// <summary>
    /// Runs the action of a push button, and the actions after it: reset, hide, show or hide layers and named page moves.
    /// Scripts are never run, and form data is never sent. Fields that change are drawn again and recalculated.
    /// </summary>
    /// <param name="field">The button.</param>
    /// <returns>What happened; <see cref="FormActionResult.None"/> when the document cannot run actions or the button has none.</returns>
    /// <returns>A cold signal giving what happened, then completing.</returns>
    public IObservable<FormActionResult> RunButton(FormField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        return Run(actions => actions.RunWidgetAction(field.PageIndex, field.Index, new TabFormActionHost(_owner, true)))
            .Do(RecalculateWhenChanged);
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose()
    {
        _pageTurns.Dispose();
        _openField.Dispose();
    }

    /// <summary>Runs the actions a page does when it opens.</summary>
    /// <param name="pageIndex">The zero based page index.</param>
    /// <returns>A cold signal giving what happened, then completing.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<FormActionResult> RunPageOpened(int pageIndex) =>
        Run(actions => actions.RunPageOpened(pageIndex, new TabFormActionHost(_owner, false)));

    /// <summary>Runs the actions a page does when it closes.</summary>
    /// <param name="pageIndex">The zero based page index.</param>
    /// <returns>A cold signal giving what happened, then completing.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<FormActionResult> RunPageClosed(int pageIndex) =>
        Run(actions => actions.RunPageClosed(pageIndex, new TabFormActionHost(_owner, false)));

    /// <summary>
    /// Runs the document's additional actions for the event the viewer reached. Like a page's actions they run on their
    /// own, so they cannot move the reader, open links or ask questions.
    /// </summary>
    /// <param name="documentEvent">The event.</param>
    /// <returns>A cold signal giving what happened, then completing.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<FormActionResult> RunDocumentEvent(FormDocumentEvent documentEvent) =>
        Run(actions => actions.RunDocumentEvent(documentEvent, new TabFormActionHost(_owner, false)));

    /// <summary>Picks a choice of a combo or list box.</summary>
    /// <param name="field">The field.</param>
    /// <param name="option">The option index.</param>
    public void Choose(FormField field, int option)
    {
        ArgumentNullException.ThrowIfNull(field);
        Refresh(field, Filler?.SelectOption(field.PageIndex, field.Index, option) == true);
        Recalculate();
    }

    /// <summary>Writes the open editor's text into its field and closes the editor.</summary>
    public void Commit()
    {
        if (Editing is not { } field)
        {
            return;
        }

        var scripts = ScriptsFor(field.Name);
        var host = HostFor(scripts);
        var problem = scripts is null ? null : Problem(scripts, EditText, AsHost(host));
        if (problem is not null)
        {
            // Keep the editor open so the value can be corrected; the message stays until dismissed.
            ApplyScriptChanges(host);
            _owner.SetNotice(LocalizedMessage.Literal(problem));
            return;
        }

        Editing = null;
        var text = scripts is null ? EditText : FormScriptRuns.Format(scripts.Format, EditText, AsHost(host));
        ApplyScriptChanges(host);
        if (string.Equals(field.Value, text, StringComparison.Ordinal))
        {
            return;
        }

        Refresh(field, Filler?.SetText(field.PageIndex, field.Index, text) == true);
        Recalculate();
    }

    /// <summary>Closes the editor without changing the field.</summary>
    public void Cancel() => Editing = null;

    /// <summary>Clears the keyboard focus from a field, as Escape does on the page.</summary>
    /// <returns><see langword="true"/> when a field had the focus.</returns>
    public bool ClearFocus()
    {
        var had = Focused is not null;
        Focused = null;
        return had;
    }

    /// <summary>Commits the editor and opens the next text field, in page order, as Tab does.</summary>
    /// <returns>The next field, or <see langword="null"/> when there is none.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public FormField? CommitAndMoveNext() => CommitAndMove(false);

    /// <summary>
    /// Commits the editor and moves to the next or previous fillable field in page order, as Tab and Shift+Tab do: a
    /// text field opens its editor, other fields take the keyboard focus. Past the last field nothing is focused, so
    /// Tab can leave the pages.
    /// </summary>
    /// <param name="backwards">Whether to move to the previous field.</param>
    /// <returns>The field moved to, the refused field when its value was not accepted, or <see langword="null"/>.</returns>
    public FormField? CommitAndMove(bool backwards)
    {
        var current = Editing ?? Focused;
        Commit();
        if (Editing is { } refused)
        {
            // The value was refused; stay on the field so it can be corrected.
            return refused;
        }

        var next = FindNeighbour(current, backwards);
        Focus(next);
        return next;
    }

    /// <summary>Gives a field the keyboard focus: a text field opens its editor; other fields show a focus ring.</summary>
    /// <param name="field">The field, or <see langword="null"/> to clear the focus.</param>
    public void Focus(FormField? field)
    {
        Focused = field;
        if (field?.Kind == FormFieldKind.Text)
        {
            _ = Activate(field);
        }
    }

    /// <summary>Acts on the focused field as Space does: ticks a check box or chooses a radio button.</summary>
    /// <returns><see langword="true"/> when the field took the key.</returns>
    public bool PressFocused()
    {
        if (Focused is not { Kind: FormFieldKind.CheckBox or FormFieldKind.RadioButton or FormFieldKind.PushButton } focused || FindCurrent(focused) is not { } field)
        {
            return false;
        }

        var handled = Activate(field);
        Focused = FindCurrent(field);
        return handled;
    }

    /// <summary>
    /// Recalculates the calculated fields from the others, as the form's calculate scripts ask, repeating until
    /// nothing changes so a total of totals settles. Results are formatted as each field's format script asks.
    /// </summary>
    public void Recalculate()
    {
        if (Filler is not { } filler || LoadScripts() is not { Count: > 0 } calculated)
        {
            return;
        }

        for (var pass = 0; pass < MaxCalculationPasses; pass++)
        {
            var values = ReadValues(filler);
            var host = calculated.Exists(static scripts => scripts.UsesPrograms) ? CreateHost(filler, values) : null;
            var changed = false;
            foreach (var scripts in calculated)
            {
                changed |= RunCalculation(scripts, filler, values, host);
            }

            changed |= host is { ChangedPages.Count: > 0 } || host is { DisplayChanged: true };
            ApplyScriptChanges(host);
            if (!changed)
            {
                return;
            }
        }
    }

    /// <summary>Finds the misspelled words in text typed into a field.</summary>
    /// <param name="text">The text.</param>
    /// <param name="output">Receives each misspelled word's place; cleared first.</param>
    public void FindMisspelled(string text, List<TextRange> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        output.Clear();
        if (string.IsNullOrEmpty(text) || !ChecksSpelling)
        {
            return;
        }

        SpellingWords.FindMisspelled(text, _owner.Services.SpellChecker, IgnoredWords(), output);
    }

    /// <summary>Gets corrections for the misspelled word at a place in the editor's text.</summary>
    /// <param name="index">A character index in <see cref="EditText"/>.</param>
    /// <param name="suggestions">Receives the corrections, after it is cleared; it stays empty when the word is spelled correctly or there is none.</param>
    /// <param name="word">The word found there, or an empty range.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void SuggestAt(int index, List<string> suggestions, out TextRange word) => SuggestIn(EditText, index, suggestions, out word);

    /// <summary>Gets corrections for the misspelled word at a place in any text, such as the words of a text box on the page.</summary>
    /// <param name="text">The text.</param>
    /// <param name="index">A character index in <paramref name="text"/>.</param>
    /// <param name="suggestions">Receives the corrections, after it is cleared; it stays empty when the word is spelled correctly or there is none.</param>
    /// <param name="word">The word found there, or an empty range.</param>
    public void SuggestIn(string text, int index, List<string> suggestions, out TextRange word)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(suggestions);
        suggestions.Clear();
        word = SpellingWords.WordAt(text, index);
        if (!ChecksSpelling || word.IsEmpty)
        {
            return;
        }

        var spelled = text.Substring(word.Start, word.Length);
        var checker = _owner.Services.SpellChecker;
        if (!checker.IsCorrect(spelled) && !IgnoredWords().Contains(spelled))
        {
            checker.Suggest(spelled, suggestions);
        }
    }

    /// <summary>Replaces a word in the editor's text with a correction.</summary>
    /// <param name="word">The word's place.</param>
    /// <param name="replacement">The correction.</param>
    public void ReplaceWord(TextRange word, string replacement)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        if (word.Start < 0 || word.Start + word.Length > EditText.Length)
        {
            return;
        }

        EditText = string.Concat(EditText.AsSpan(0, word.Start), replacement, EditText.AsSpan(word.Start + word.Length));
    }

    /// <summary>Keeps a word as it is spelled, here and in every field from now on.</summary>
    /// <param name="word">The word.</param>
    public void IgnoreWord(string word)
    {
        if (string.IsNullOrWhiteSpace(word) || IgnoredWords().Contains(word))
        {
            return;
        }

        _owner.Services.Settings.IgnoredWords.Add(word);
        _ = IgnoredWords().Add(word);
        _owner.Services.SaveSettings();
        KeptWordsVersion++;
    }

    /// <summary>Determines whether a field can be moved to with the keyboard and filled in.</summary>
    /// <param name="field">The field.</param>
    /// <returns><see langword="true"/> for fields that are not read-only and that the viewer fills.</returns>
    private static bool IsFillable(FormField field) =>
        !field.IsReadOnly && field.Kind is FormFieldKind.Text or FormFieldKind.CheckBox or FormFieldKind.RadioButton or FormFieldKind
        .ComboBox or FormFieldKind.ListBox or FormFieldKind.PushButton;

    /// <summary>Adds the fillable fields of one page in the page's tab order, then any the order does not list.</summary>
    /// <param name="all">The fillable fields so far.</param>
    /// <param name="fields">The fields of the page, in widget order.</param>
    /// <param name="sequence">The widget indexes in tab order; empty when the page names none.</param>
    private static void AddInTabOrder(List<FormField> all, List<FormField> fields, List<int> sequence)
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
    private static string? Problem(FieldScripts scripts, string text, IFormScriptHost host)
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
    private static IFormScriptHost AsHost(FormsScriptHost? host) => host ?? (IFormScriptHost)EmptyFormScriptHost.Instance;

    /// <summary>Ends the actions quietly when the tab or its document closed under them, and fails otherwise.</summary>
    /// <param name="error">The failure.</param>
    /// <returns>A signal giving nothing happened, or failing with the same error.</returns>
    private static IObservable<FormActionResult> Closed(Exception error) =>
        error is OperationCanceledException or InvalidOperationException ? Signal.Return(FormActionResult.None) : Signal.Throw<FormActionResult>(error);

    /// <inheritdoc/>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    void ILocalisationChildren.Refresh(HashSet<object> visited) => LocalisationRefresh.RefreshCore(_owner, visited);

    /// <summary>Redraws the page of a changed field.</summary>
    /// <param name="field">The field.</param>
    /// <param name="changed">Whether it changed.</param>
    private void Refresh(FormField field, bool changed)
    {
        if (changed)
        {
            LastPageChange = LastPageChange.Next(field.PageIndex);
        }
    }

    /// <summary>Runs one field's calculate script and writes the result to the field.</summary>
    /// <param name="scripts">The field's scripts.</param>
    /// <param name="filler">The form.</param>
    /// <param name="values">The fields' values, kept up to date.</param>
    /// <param name="host">The form as sandboxed programs see it, or <see langword="null"/> when no field has a program.</param>
    /// <returns><see langword="true"/> when the field's value changed.</returns>
    private bool RunCalculation(FieldScripts scripts, IFormFiller filler, Dictionary<string, string> values, FormsScriptHost? host)
    {
        string text;
        if (scripts.Calculate.Function == FormScriptFunction.Program && host is not null)
        {
            if (!FormScriptRuns.TryCalculate(scripts.Calculate, values.GetValueOrDefault(scripts.Name, string.Empty), host, out var raw))
            {
                return false;
            }

            text = FormScriptRuns.Format(scripts.Format, raw, host);
        }
        else if (FormScriptEngine.TryCalculate(scripts.Calculate, name => values.GetValueOrDefault(name), out var result))
        {
            text = FormScriptEngine.Format(scripts.Format, FormNumbers.Plain(result));
        }
        else
        {
            return false;
        }

        if (string.Equals(values.GetValueOrDefault(scripts.Name), text, StringComparison.Ordinal) || !filler.SetText(scripts.PageIndex, scripts.Index, text))
        {
            return false;
        }

        values[scripts.Name] = text;
        LastPageChange = LastPageChange.Next(scripts.PageIndex);
        return true;
    }

    /// <summary>Makes the form as sandboxed scripts see it, for a field whose scripts include a program.</summary>
    /// <param name="scripts">The field's scripts, or <see langword="null"/>.</param>
    /// <returns>The host, or <see langword="null"/> when no program runs or the form cannot be filled.</returns>
    private FormsScriptHost? HostFor(FieldScripts? scripts) =>
        scripts is { UsesPrograms: true } && Filler is { } filler ? CreateHost(filler, ReadValues(filler)) : null;

    /// <summary>Makes the form as sandboxed scripts see it.</summary>
    /// <param name="filler">The form.</param>
    /// <param name="values">The fields' values by name.</param>
    /// <returns>The host.</returns>
    private FormsScriptHost CreateHost(IFormFiller filler, Dictionary<string, string> values)
    {
        var fields = new Dictionary<string, FormField>(StringComparer.Ordinal);
        for (var page = 0; page < _owner.PageCount; page++)
        {
            _scratch.Clear();
            filler.GetFields(page, _scratch);
            foreach (var field in _scratch)
            {
                _ = fields.TryAdd(field.Name, field);
            }
        }

        return new(filler, DocumentFeature<IFormVisibility>.Get(_owner.TryGetDocument()), fields, values, _scriptReadOnly, message => _owner.Notice = message);
    }

    /// <summary>Redraws what a sandboxed script changed in the form.</summary>
    /// <param name="host">The form the script ran in, or <see langword="null"/>.</param>
    private void ApplyScriptChanges(FormsScriptHost? host)
    {
        if (host is null)
        {
            return;
        }

        foreach (var page in host.ChangedPages)
        {
            LastPageChange = LastPageChange.Next(page);
        }

        if (host.DisplayChanged)
        {
            RefreshAllPages();
        }
    }

    /// <summary>Picks a choice of a combo or list box.</summary>
    /// <param name="choice">The field and option.</param>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ChooseOption(FormChoice choice) => Choose(choice.Field, choice.Option);

    /// <summary>Finds the fillable field after or before one, in page order, or the first or last when there is none.</summary>
    /// <param name="current">The current field, or <see langword="null"/>.</param>
    /// <param name="backwards">Whether to look backwards.</param>
    /// <returns>The field, or <see langword="null"/> past either end.</returns>
    private FormField? FindNeighbour(FormField? current, bool backwards)
    {
        var all = FillableFields();
        var at = current is null ? -1 : all.FindIndex(field => field.PageIndex == current.PageIndex && field.Index == current.Index);
        if (current is null || at < 0)
        {
            return all.Count == 0 ? null : all[backwards ? ^1 : 0];
        }

        var next = at + (backwards ? -1 : 1);
        return (uint)next < (uint)all.Count ? all[next] : null;
    }

    /// <summary>Lists every field that can be filled in, in page order.</summary>
    /// <returns>The fields.</returns>
    private List<FormField> FillableFields()
    {
        var all = new List<FormField>();
        if (Filler is not { HasForm: true } filler)
        {
            return all;
        }

        var order = DocumentFeature<IFormOrder>.Get(_owner.TryGetDocument());
        var sequence = new List<int>();
        for (var page = 0; page < _owner.PageCount; page++)
        {
            _scratch.Clear();
            filler.GetFields(page, _scratch);
            sequence.Clear();
            order?.GetTabOrder(page, sequence);
            AddInTabOrder(all, _scratch, sequence);
        }

        return all;
    }

    /// <summary>Reads a field again, with its current value.</summary>
    /// <param name="field">The field.</param>
    /// <returns>The field as it is now, or <see langword="null"/>.</returns>
    private FormField? FindCurrent(FormField field)
    {
        if (Filler is not { } filler)
        {
            return null;
        }

        _scratch.Clear();
        filler.GetFields(field.PageIndex, _scratch);
        foreach (var candidate in _scratch)
        {
            if (candidate.Index == field.Index)
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>Reads every field's value by name.</summary>
    /// <param name="filler">The form.</param>
    /// <returns>The values.</returns>
    private Dictionary<string, string> ReadValues(IFormFiller filler)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var page = 0; page < _owner.PageCount; page++)
        {
            _scratch.Clear();
            filler.GetFields(page, _scratch);
            foreach (var field in _scratch)
            {
                _ = values.TryAdd(field.Name, field.Kind is FormFieldKind.CheckBox or FormFieldKind.RadioButton && !field.IsChecked ? string.Empty : field.Value);
            }
        }

        return values;
    }

    /// <summary>Gets a field's scripts by name.</summary>
    /// <param name="name">The field's name.</param>
    /// <returns>The scripts, or <see langword="null"/> when it has none HyperPDF runs.</returns>
    private FieldScripts? ScriptsFor(string name)
    {
        _ = LoadScripts();
        return _scripts?.GetValueOrDefault(name);
    }

    /// <summary>Reads the form's scripts once, returning the calculated fields.</summary>
    /// <returns>The calculated fields, or <see langword="null"/> when the document has no scripts.</returns>
    private List<FieldScripts>? LoadScripts()
    {
        if (_scripts is not null)
        {
            return _calculated;
        }

        _scripts = [with(StringComparer.Ordinal)];
        _calculated = [];
        if (_owner.TryGetDocument()?.Library is not { } library)
        {
            return _calculated;
        }

        var all = new List<FieldScripts>();
        for (var page = 0; page < _owner.PageCount; page++)
        {
            PdfFormScripts.GetFieldScripts(library, page, all);
        }

        foreach (var scripts in all)
        {
            _ = _scripts.TryAdd(scripts.Name, scripts);
            if (scripts.Calculate.Function != FormScriptFunction.Unknown)
            {
                _calculated.Add(scripts);
            }
        }

        OrderCalculations(_calculated);
        return _calculated;
    }

    /// <summary>Puts the calculated fields in the order the form lists them (<c>/CO</c>); fields it does not list follow in page order.</summary>
    /// <param name="calculated">The calculated fields in page order, reordered in place.</param>
    private void OrderCalculations(List<FieldScripts> calculated)
    {
        if (calculated.Count < 2 || DocumentFeature<IFormOrder>.Get(_owner.TryGetDocument()) is not
            {
            } source)
        {
            return;
        }

        var listed = new List<string>();
        source.GetCalculationOrder(listed);
        if (listed.Count == 0)
        {
            return;
        }

        var position = new Dictionary<string, int>(listed.Count, StringComparer.Ordinal);
        foreach (var name in listed)
        {
            _ = position.TryAdd(name, position.Count);
        }

        // List.Sort is not stable, so the page order is kept as the tie-break.
        var pageOrder = new Dictionary<FieldScripts, int>(calculated.Count, ReferenceEqualityComparer.Instance);
        foreach (var scripts in calculated)
        {
            pageOrder[scripts] = pageOrder.Count;
        }

        calculated.Sort(
            (a, b) =>
{
    var byListed = position.GetValueOrDefault(a.Name, int.MaxValue).CompareTo(position.GetValueOrDefault(b.Name, int.MaxValue));
    return byListed != 0 ? byListed : pageOrder[a].CompareTo(pageOrder[b]);
    });
    }

    /// <summary>Starts a push button's action. The action runs in the background so the click returns at once.</summary>
    /// <param name="field">The button.</param>
    /// <returns><see langword="true"/> when the document can run the button's action.</returns>
    private bool StartButton(FormField field)
    {
        Focused = field;
        if (Actions is null || RunButtonActionCommand is not ICommand command || !command.CanExecute(field))
        {
            return false;
        }

        command.Execute(field);
        return true;
    }

    /// <summary>Runs a push button's action.</summary>
    /// <param name="field">The button.</param>
    /// <returns>A signal giving what happened.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<FormActionResult> RunButtonAction(FormField field) => RunButton(field);

    /// <summary>Runs one action call of the document's form actions, then redraws the pages it changed.</summary>
    /// <param name="run">The library call.</param>
    /// <returns>A cold signal giving what happened; nothing happened when the tab or its document closed under the actions.</returns>
    private IObservable<FormActionResult> Run(Func<IFormActions, IObservable<FormActionResult>> run) =>
        Actions is not { } actions
            ? Signal.Return(FormActionResult.None)

            : run(actions)
                .TakeUntil(_owner.LifetimeToken)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Do(RedrawWhenChanged)
                .Catch<FormActionResult, Exception>(Closed);

    /// <summary>Redraws every page when the actions changed fields or layers.</summary>
    /// <param name="result">What the actions did.</param>
    private void RedrawWhenChanged(FormActionResult result)
    {
        if ((result & (FormActionResult.Changed | FormActionResult.LayersChanged)) != 0)
        {
            RefreshAllPages();
        }
    }

    /// <summary>Recalculates the fields when the actions changed fields or layers.</summary>
    /// <param name="result">What the actions did.</param>
    private void RecalculateWhenChanged(FormActionResult result)
    {
        if ((result & (FormActionResult.Changed | FormActionResult.LayersChanged)) != 0)
        {
            Recalculate();
        }
    }

    /// <summary>Queues the close actions of the page that was shown and the open actions of the page that is shown now.</summary>
    /// <param name="page">The page that became the current page.</param>
    /// <returns><see langword="true"/> when a turn was queued; a page without actions queues nothing, so no command run starts.</returns>
    private bool QueueTurn(int page)
    {
        // One lookup of the actions per turn. A page the document says has no actions queues nothing, which keeps the order of the rest.
        if (Actions is not { } actions)
        {
            return false;
        }

        var queued = false;
        if (actions.HasPageActions(_shownPage))
        {
            _pendingTurns.Enqueue(new(_shownPage, false));
            queued = true;
        }

        if (actions.HasPageActions(page))
        {
            _pendingTurns.Enqueue(new(page, true));
            queued = true;
        }

        _shownPage = page;
        return queued;
    }

    /// <summary>Runs the actions of the pages that turned, in the order they turned, until none wait.</summary>
    /// <param name="pageIndex">The zero based page index that started the run; it is already queued.</param>
    /// <returns>A signal that ends once no turn waits.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> PageTurned(int pageIndex)
    {
        _ = pageIndex;
        return LazySequence.Concat(Turns()).Count().Select(static _ => RxVoid.Default);
    }

    /// <summary>Makes the run of each waiting turn, one at a time as the caller moves along, so turns queued meanwhile are run too.</summary>
    /// <returns>A cold signal per turn.</returns>
    private IEnumerable<IObservable<FormActionResult>> Turns()
    {
        while (_pendingTurns.TryDequeue(out var turn))
        {
            yield return turn.Opened ? RunPageOpened(turn.Page) : RunPageClosed(turn.Page);
        }
    }

    /// <summary>Redraws every page, after an action changed fields, hid fields or switched layers.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void RefreshAllPages() => LastPageChange = LastPageChange.Next(PageChange.AllPages);

    /// <summary>
    /// Reads the fields on a page, keeping them until the tab's content version moves on or the filler changes. Every
    /// field edit, script change, reload and page change moves the content version, so a kept list is never stale.
    /// </summary>
    /// <param name="filler">The document's form filler.</param>
    /// <param name="page">The page.</param>
    /// <returns>The fields on the page.</returns>
    private FormField[] FieldsOn(IFormFiller filler, int page)
    {
        var version = _owner.ContentVersion;
        if (!ReferenceEquals(filler, _cachedFiller) || version != _cachedVersion)
        {
            _fieldsByPage.Clear();
            _cachedFiller = filler;
            _cachedVersion = version;
        }

        ref var fields = ref CollectionsMarshal.GetValueRefOrAddDefault(_fieldsByPage, page, out _);
        if (fields is null)
        {
            _scratch.Clear();
            filler.GetFields(page, _scratch);
            fields = [.. _scratch];
        }

        return fields;
    }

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

    /// <summary>Replaces a misspelled word with the chosen correction.</summary>
    /// <param name="fix">The word and its correction.</param>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Correct(SpellingFix fix) => ReplaceWord(fix.Word, fix.Replacement);

    /// <summary>Keeps a word as it is spelled.</summary>
    /// <param name="word">The word.</param>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void KeepSpelling(string word) => IgnoreWord(word);

    /// <summary>Gets the words the reader chose to keep, read from the settings once.</summary>
    /// <returns>The words, compared without case.</returns>
    private HashSet<string> IgnoredWords() => _keptWords ??= new(_owner.Services.Settings.IgnoredWords, StringComparer.OrdinalIgnoreCase);

    /// <summary>A page that is waiting to run its open or close actions.</summary>
    /// <param name="Page">The zero based page index.</param>
    /// <param name="Opened"><see langword="true"/> for the open actions, <see langword="false"/> for the close actions.</param>
    private readonly record struct PageTurn(int Page, bool Opened);

    /// <summary>The fields the editor is open on.</summary>
    /// <param name="Editing">The text field, or <see langword="null"/>.</param>
    /// <param name="Choosing">The box, or <see langword="null"/>.</param>
    private readonly record struct OpenField(FormField? Editing, FormField? Choosing);
}
