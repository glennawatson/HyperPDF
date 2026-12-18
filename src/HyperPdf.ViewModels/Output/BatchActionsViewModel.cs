// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using HyperPdf.Core.Search;
using HyperPresentation.Core.Reactive;
using ReactiveUI.Binding;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Output;

/// <summary>Chooses, saves and reruns a local series of operations on PDF files.</summary>
[DebuggerDisplay("BatchActionsViewModel: {InputCount} inputs, running {IsRunning}")]
public sealed partial class BatchActionsViewModel : ReactiveObject, IDisposable
{
    /// <summary>The engine and local services.</summary>
    private readonly AppServices _services;

    /// <summary>Owns the active run.</summary>
    private readonly IDisposable _lifetime;

    /// <summary>Cancelled when the dialog is disposed, which stops file reads and writes still going.</summary>
    private readonly CancellationTokenSource _closed = new();

    /// <summary>The token of <see cref="_closed"/>, kept so that it can still be read after the source is disposed.</summary>
    private readonly CancellationToken _closedToken;

    /// <summary>The chosen input files.</summary>
    private string[] _inputs = [];

    /// <summary>Counts the successful copies in the current run.</summary>
    private int _saved;

    /// <summary>Initializes a new instance of the <see cref="BatchActionsViewModel"/> class.</summary>
    /// <param name="services">The application services.</param>
    internal BatchActionsViewModel(AppServices services)
    {
        _services = services;
        _closedToken = _closed.Token;
        _lifetime = this.WhenChanged(static m => m.BatchRun).OwnLatest().SubscribeSafeErrors(ErrorTrace.Write);
    }

    /// <summary>Gets the request to choose input files.</summary>
    public Interaction<RxVoid, string[]> InputsInteraction { get; } = new();

    /// <summary>Gets the request to choose an input folder.</summary>
    public Interaction<RxVoid, string?> InputFolderInteraction { get; } = new();

    /// <summary>Gets the request to choose the destination folder.</summary>
    public Interaction<RxVoid, string?> OutputFolderInteraction { get; } = new();

    /// <summary>Gets the request to choose a saved action.</summary>
    public Interaction<RxVoid, string?> LoadInteraction { get; } = new();

    /// <summary>Gets the request to choose where the action is saved.</summary>
    public Interaction<string, string?> SaveInteraction { get; } = new();

    /// <summary>Gets or sets whether to remove document details.</summary>
    [Reactive]
    public partial bool RemoveMetadata { get; set; }

    /// <summary>Gets or sets whether to remove scripts.</summary>
    [Reactive]
    public partial bool RemoveScripts { get; set; }

    /// <summary>Gets or sets whether to remove attached files.</summary>
    [Reactive]
    public partial bool RemoveAttachments { get; set; }

    /// <summary>Gets or sets whether to losslessly optimise the copies.</summary>
    [Reactive]
    public partial bool Optimize { get; set; } = true;

    /// <summary>Gets the folder receiving the processed files.</summary>
    [Reactive]
    public partial string OutputFolder { get; private set; } = string.Empty;

    /// <summary>Gets the number of chosen files.</summary>
    [Reactive]
    public partial int InputCount { get; private set; }

    /// <summary>Gets whether the action is running.</summary>
    [Reactive]
    public partial bool IsRunning { get; private set; }

    /// <summary>Gets the progress or file error message.</summary>
    [Reactive]
    public partial string Status { get; private set; } = string.Empty;

    /// <summary>Gets the file outcomes in processing order.</summary>
    public ObservableCollection<string> Results { get; } = [];

    /// <summary>Gets whether at least one action is chosen.</summary>
    public bool HasActions => RemoveMetadata || RemoveScripts || RemoveAttachments || Optimize;

    /// <summary>Gets or sets the run cancelled when the dialog closes.</summary>
    [Reactive]
    private partial CancellationDisposable? BatchRun { get; set; }

    /// <inheritdoc/>
    public void Dispose()
    {
        _lifetime.Dispose();
        _closed.Cancel();
        _closed.Dispose();
    }

    /// <summary>Saves the current recipe into the temporary stream.</summary>
    /// <param name="stream">The JSON destination.</param>
    /// <param name="recipe">The chosen operations.</param>
    /// <param name="token">Cancels the save.</param>
    /// <returns>Whether writing finished.</returns>
    private static async Task<bool> WriteRecipeAsync(Stream stream, BatchActionRecipe recipe, CancellationToken token)
    {
        await JsonSerializer.SerializeAsync(stream, recipe, BatchActionJsonContext.Default.BatchActionRecipe, token).ConfigureAwait(false);
        return true;
    }

    /// <summary>Chooses the files for the batch.</summary>
    /// <returns>A signal ending when the user chooses files or cancels.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> ChooseInputs() => InputsInteraction.Handle(RxVoid.Default).ToSignal().Select(SetInputs);

    /// <summary>Lists the PDFs in a chosen folder.</summary>
    /// <returns>A signal ending when the folder is read or the choice is cancelled.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> ChooseInputFolder() => InputFolderInteraction.Handle(RxVoid.Default).ToSignal()
        .SwitchMap(folder => string.IsNullOrEmpty(folder)
            ? Signal.Return(Array.Empty<string>())
            : Signal.Start(() => FolderSearch.FindFiles(folder, false).ToArray(), TaskPoolSequencer.Default))
        .ObserveOn(RxSchedulers.MainThreadScheduler)
        .Select(SetInputs);

    /// <summary>Chooses where the processed files go.</summary>
    /// <returns>A signal ending when the user chooses a folder or cancels.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> ChooseOutputFolder() => OutputFolderInteraction.Handle(RxVoid.Default).ToSignal().Select(folder =>
    {
        OutputFolder = folder ?? OutputFolder;
        return RxVoid.Default;
    });

    /// <summary>Loads the operations from a saved action file.</summary>
    /// <returns>A signal ending with the load or cancellation.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> LoadAction() => LoadInteraction.Handle(RxVoid.Default).ToSignal()
        .SwitchMap(path => string.IsNullOrEmpty(path)
            ? Signal.Return(RxVoid.Default)
            : Signal.FromAsync(token => BatchActions.ReadAsync(path, token), _closedToken).ObserveOn(RxSchedulers.MainThreadScheduler).Select(ApplyRecipe));

    /// <summary>Saves the selected operations for a later run.</summary>
    /// <returns>A signal ending with the save or cancellation.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> SaveAction() => SaveInteraction.Handle("HyperPDF action.json").ToSignal()
        .SwitchMap(path => string.IsNullOrEmpty(path) ? Signal.Return(RxVoid.Default) : SaveRecipe(path, Options()));

    /// <summary>Processes each selected PDF in order.</summary>
    /// <returns>A signal ending when the run stops.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> Run()
    {
        if (IsRunning || !HasActions || _inputs.Length == 0 || !Directory.Exists(OutputFolder))
        {
            return Signal.Return(RxVoid.Default);
        }

        var run = new CancellationDisposable();
        BatchRun = run;
        IsRunning = true;
        _saved = 0;
        Results.Clear();
        Status = UiText.Format("Processing {0} files…", _inputs.Length);
        var token = run.Token;
        return LazySequence.Concat(Files(_inputs, OutputFolder, Options(), token))
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Do(Record)
            .Count()
            .Select(_ => Complete(token.IsCancellationRequested))
            .Catch<RxVoid, OperationCanceledException>(_ => Signal.Return(Complete(true)))
            .Catch<RxVoid, Exception>(StoppedByError)
            .Finally(() => Finish(run));
    }

    /// <summary>Stops the file being processed and keeps completed files.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Stop() => BatchRun = null;

    /// <summary>Keeps selected input files.</summary>
    /// <param name="paths">The chosen files.</param>
    /// <returns>The completion value.</returns>
    private RxVoid SetInputs(string[] paths)
    {
        if (paths.Length > 0)
        {
            _inputs = paths;
            InputCount = paths.Length;
        }

        return RxVoid.Default;
    }

    /// <summary>Uses the choices from an opened recipe.</summary>
    /// <param name="recipe">The saved choices, or null when unreadable.</param>
    /// <returns>The completion value.</returns>
    private RxVoid ApplyRecipe(BatchActionRecipe? recipe)
    {
        if (recipe is null)
        {
            Status = UiText.Get("Choose a valid HyperPDF action file.");
            return RxVoid.Default;
        }

        RemoveMetadata = recipe.Metadata;
        RemoveScripts = recipe.Scripts;
        RemoveAttachments = recipe.Attachments;
        Optimize = recipe.Optimize;
        Status = UiText.Get("Loaded the saved action.");
        return RxVoid.Default;
    }

    /// <summary>Snapshots the chosen operations.</summary>
    /// <returns>The current recipe.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private BatchActionRecipe Options() => new(BatchActionRecipe.CurrentVersion, RemoveMetadata, RemoveScripts, RemoveAttachments, Optimize);

    /// <summary>Writes a recipe as local JSON.</summary>
    /// <param name="path">The chosen path.</param>
    /// <param name="recipe">The operations to save.</param>
    /// <returns>A signal ending with the write.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> SaveRecipe(string path, BatchActionRecipe recipe) => CopyFile.WriteSignal(
            path,
            $".{Guid.NewGuid():N}.tmp",
            stream => Signal.FromAsync(token => WriteRecipeAsync(stream, recipe, token), _closedToken),
            static saved => saved)
        .Select(_ => Show(UiText.Format("Saved the action to {0}.", Path.GetFileName(path))))
        .Catch<RxVoid, IOException>(error => Signal.Return(Show(error.Message)))
        .Catch<RxVoid, UnauthorizedAccessException>(error => Signal.Return(Show(error.Message)));

    /// <summary>Returns one operation per input, leaving all subsequent work deferred.</summary>
    /// <param name="inputs">The source files.</param>
    /// <param name="folder">The output folder.</param>
    /// <param name="recipe">The selected operations.</param>
    /// <param name="token">Cancels the batch run.</param>
    /// <returns>Each file's result in processing order.</returns>
    private IEnumerable<IObservable<FileOutcome>> Files(string[] inputs, string folder, BatchActionRecipe recipe, CancellationToken token)
    {
        foreach (var path in inputs)
        {
            if (token.IsCancellationRequested)
            {
                yield break;
            }

            yield return Signal.FromAsync(
                    async linked => new FileOutcome(
                        Path.GetFileName(path),
                        await BatchActions.ProcessAsync(_services.Engine, path, folder, recipe, linked).ConfigureAwait(false)),
                    token)
                .SubscribeOn(TaskPoolSequencer.Default);
        }
    }

    /// <summary>Records a processed or refused file.</summary>
    /// <param name="file">The local file's outcome.</param>
    private void Record(FileOutcome file)
    {
        _saved += file.Problem is null ? 1 : 0;
        Results.Add(file.Problem is { } problem ? UiText.Format("{0} · {1}", file.Name, problem) : UiText.Format("{0} · saved", file.Name));
        Status = UiText.Format("Processed {0} of {1} files.", Results.Count, InputCount);
    }

    /// <summary>Shows the final file counts.</summary>
    /// <param name="stopped">Whether the reader stopped early.</param>
    /// <returns>The completion value.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private RxVoid Complete(bool stopped)
    {
        var summary = stopped ? "Stopped. Saved {0} copies." : "Saved {0} copies.";
        var failed = Results.Count - _saved;
        return Show(failed == 0 ? UiText.Format(summary, _saved) : UiText.Format("{0} Could not save {1} files.", UiText.Format(summary, _saved), failed));
    }

    /// <summary>Logs an unexpected error and shows that the batch stopped early.</summary>
    /// <param name="error">The error that stopped the run.</param>
    /// <returns>A signal ending the batch.</returns>
    private IObservable<RxVoid> StoppedByError(Exception error)
    {
        ErrorTrace.Write(error);
        return Signal.Return(Show(UiText.Format("Stopped after an unexpected error. Saved {0} copies.", _saved)));
    }

    /// <summary>Presents a status message.</summary>
    /// <param name="message">The message shown.</param>
    /// <returns>The completion value.</returns>
    private RxVoid Show(string message)
    {
        Status = message;
        return RxVoid.Default;
    }

    /// <summary>Releases the completed run.</summary>
    /// <param name="run">The token source used for this run.</param>
    private void Finish(CancellationDisposable run)
    {
        if (ReferenceEquals(BatchRun, run))
        {
            BatchRun = null;
        }

        IsRunning = false;
    }

    /// <summary>One input file's name and error, if any.</summary>
    /// <param name="Name">The source file name.</param>
    /// <param name="Problem">Why it did not produce a copy.</param>
    private readonly record struct FileOutcome(string Name, string? Problem);
}
