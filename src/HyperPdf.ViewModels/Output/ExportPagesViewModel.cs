// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Exporting;
using HyperPdf.Core.Printing;
using HyperPresentation.Core.Reactive;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Output;

/// <summary>
/// The "Export Pages" window: a file format, which pages, a resolution for pictures, a save button that asks where to
/// save, a busy bar with Cancel, and a plain-words summary. The open file is never changed. A format that holds one page
/// per file writes a numbered file for each page chosen.
/// </summary>
[DebuggerDisplay("ExportPagesViewModel: {FileName}")]
public sealed partial class ExportPagesViewModel : ReactiveObject, ICopyWindowRequest, ILocalisationChildren
{
    /// <summary>The ending of the temporary file each export is written to.</summary>
    private const string TemporarySuffix = ".export";

    /// <summary>The status shown before anything has happened.</summary>
    private const string ReadyStatus = "Ready. Choose a format and pages, then Export.";

    /// <summary>The bar's value once every file is saved.</summary>
    private const double FullBar = 100;

    /// <summary>Why a chosen destination was refused.</summary>
    private const string OverwriteMessage = "That would replace the file you have open. Choose a different name.";

    /// <summary>The digits in the page number of a numbered file, so the files sort in page order.</summary>
    private const int NumberWidth = 3;

    /// <summary>The exporter the open document provides.</summary>
    private readonly IPageFileExporter _exporter;

    /// <summary>The path of the open document, which must never be overwritten.</summary>
    private readonly string _sourcePath;

    /// <summary>The pages in the open document.</summary>
    private readonly int _pageCount;

    /// <summary>The zero based page on screen when the window opened.</summary>
    private readonly int _currentPage;

    /// <summary>Whether a run is not in progress, so an export can start.</summary>
    private readonly IObservable<bool> _canSave;

    /// <summary>Whether a run is in progress, so it can be cancelled.</summary>
    private readonly IObservable<bool> _canCancel;

    /// <summary>Owns the run in progress until the window closes.</summary>
    private readonly MultipleDisposable _subscriptions = [];

    /// <summary>The retained status message.</summary>
    private LocalizedMessage _status = LocalizedMessage.Get(UiText, ReadyStatus);

    /// <summary>The retained error message.</summary>
    private LocalizedMessage _error;

    /// <summary>The retained export summary.</summary>
    private ExportPagesSummary? _summary;

    /// <summary>Initializes a new instance of the <see cref="ExportPagesViewModel"/> class.</summary>
    /// <param name="exporter">The open document's page exporter.</param>
    /// <param name="sourcePath">The path of the open document.</param>
    /// <param name="pageCount">The pages in the open document.</param>
    /// <param name="currentPage">The zero based page on screen.</param>
    public ExportPagesViewModel(IPageFileExporter exporter, string sourcePath, int pageCount, int currentPage)
    {
        ArgumentNullException.ThrowIfNull(exporter);
        ArgumentException.ThrowIfNullOrEmpty(sourcePath);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageCount);
        _exporter = exporter;
        _sourcePath = sourcePath;
        _pageCount = pageCount;
        _currentPage = Math.Clamp(currentPage, 0, pageCount - 1);
        FileName = Path.GetFileName(sourcePath);
        SelectedFormat = PageFileFormats.All[0];
        SelectedScope = Scopes[0];
        Dpi = PageFileExportOptions.DefaultDpi;
        IncludeMarkup = PageFileExportOptions.Default.IncludeMarkup;
        PagesText = (_currentPage + 1).ToString(CultureInfo.InvariantCulture);
        _canSave = this.WhenChanged(static vm => vm.IsRunning).Select(static running => !running);
        _canCancel = this.WhenChanged(static vm => vm.IsRunning);
        _subscriptions.Add(this.WhenChanged(static vm => vm.Run).OwnLatest().SubscribeSafeErrors(ErrorTrace.Write));
    }

    /// <summary>Gets the file formats to choose from.</summary>
    public PageFileFormatInfo[] Formats => PageFileFormats.All;

    /// <summary>Gets the choices of which pages to export.</summary>
    public ExportPagesScopeChoice[] Scopes { get; } =
    [
        new(ExportPagesScopeKind.CurrentPage, "The page on screen"),
        new(ExportPagesScopeKind.AllPages, "All pages"),
        new(ExportPagesScopeKind.Range, "Pages I type, such as 1-3, 7"),
    ];

    /// <summary>Gets the name of the open document.</summary>
    public string FileName { get; }

    /// <summary>Gets the interaction asking where to save; the input is the suggested file name.</summary>
    public Interaction<string, string?> SaveInteraction { get; } = new();

    /// <summary>Gets or sets the chosen file format.</summary>
    [Reactive]
    public partial PageFileFormatInfo SelectedFormat { get; set; }

    /// <summary>Gets or sets the chosen pages.</summary>
    [Reactive]
    public partial ExportPagesScopeChoice SelectedScope { get; set; }

    /// <summary>Gets or sets the pages typed for the range choice, such as <c>1-3, 7</c>.</summary>
    [Reactive]
    public partial string PagesText { get; set; }

    /// <summary>Gets or sets the resolution of pictures in dots to the inch.</summary>
    [Reactive]
    public partial int Dpi { get; set; }

    /// <summary>Gets or sets a value indicating whether comments, form fields and other marks are drawn.</summary>
    [Reactive]
    public partial bool IncludeMarkup { get; set; }

    /// <summary>Gets a value indicating whether an export is running.</summary>
    [Reactive]
    public partial bool IsRunning { get; private set; }

    /// <summary>Gets how full the bar is, from 0 to 100.</summary>
    [Reactive]
    public partial double ProgressPercent { get; private set; }

    /// <summary>Gets what the run is doing now, or how it ended.</summary>
    public string StatusText { get => _status.Value ?? string.Empty; private set => SetStatus(LocalizedMessage.Literal(value)); }

    /// <summary>Gets what went wrong, or <see langword="null"/>.</summary>
    public string? Error { get => _error.Value; private set => SetError(LocalizedMessage.Literal(value)); }

    /// <summary>Gets the plain-words summary of the last finished run; empty before one finishes.</summary>
    [Reactive]
    public partial string ResultText { get; private set; } = string.Empty;

    /// <summary>Gets the file name suggested for the export.</summary>
    public string SuggestedName => Path.GetFileNameWithoutExtension(FileName) + SelectedFormat.Extension;

    /// <summary>Gets or sets the run in progress, which disposing cancels, or <see langword="null"/> when none is.</summary>
    [Reactive]
    private partial CancellationDisposable? Run { get; set; }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _subscriptions.Dispose();

    /// <summary>Works out the zero based pages the window describes.</summary>
    /// <param name="pages">Receives the pages.</param>
    /// <returns><see langword="true"/> when the choice names at least one page in the document.</returns>
    public bool TryGetPages(List<int> pages)
    {
        ArgumentNullException.ThrowIfNull(pages);
        pages.Clear();
        switch (SelectedScope.Kind)
        {
            case ExportPagesScopeKind.CurrentPage:
            {
                pages.Add(_currentPage);
                return true;
            }

            case ExportPagesScopeKind.AllPages:
            {
                for (var page = 0; page < _pageCount; page++)
                {
                    pages.Add(page);
                }

                return true;
            }

            default:
            {
                return PageRanges.TryParse(PagesText, _pageCount, pages);
            }
        }
    }

    /// <summary>Makes the path of one page's file when a format holds one page per file.</summary>
    /// <param name="path">The path the person chose.</param>
    /// <param name="page">The zero based page.</param>
    /// <returns>The path with the page number before the ending.</returns>
    internal static string NumberedPath(string path, int page)
    {
        var extension = Path.GetExtension(path);
        var number = (page + 1).ToString(CultureInfo.InvariantCulture).PadLeft(NumberWidth, '0');
        return string.Concat(path.AsSpan(0, path.Length - extension.Length), "-", number, extension);
    }

    void ILocalisationChildren.Refresh(HashSet<object> visited)
    {
        this.RaisePropertyChanged(nameof(StatusText));
        this.RaisePropertyChanged(nameof(Error));
        this.RaisePropertyChanged(nameof(Formats));
        this.RaisePropertyChanged(nameof(SelectedFormat));
        if (_summary is { Problem: null } summary)
        {
            ResultText = ExportPagesText.Describe(summary);
        }

        LocalisationRefresh.RefreshCore(Scopes, visited);
    }

    /// <summary>Determines whether two paths name the same file.</summary>
    /// <param name="first">The first path.</param>
    /// <param name="second">The second path.</param>
    /// <returns><see langword="true"/> when they do.</returns>
    private static bool IsSameFile(string first, string second)
    {
        var comparison = OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        return string.Equals(Path.GetFullPath(first), Path.GetFullPath(second), comparison);
    }

    /// <summary>Sets the displayed message while retaining its resource identity.</summary>
    /// <param name="message">The retained message.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void SetStatus(in LocalizedMessage message) => this.RaiseAndSetIfChanged(ref _status, message, nameof(StatusText));

    /// <summary>Sets the displayed message while retaining its resource identity.</summary>
    /// <param name="message">The retained message.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void SetError(in LocalizedMessage message) => this.RaiseAndSetIfChanged(ref _error, message, nameof(Error));

    /// <summary>Stops the export in progress.</summary>
    [ReactiveCommand(CanExecute = nameof(_canCancel))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Cancel() => Run = null;

    /// <summary>Stops any export in progress and asks the window to close.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Close() => Cancel();

    /// <summary>Asks where to save, then writes the pages there.</summary>
    /// <returns>A signal that ends when the pages are written, refused, stopped or the choice was given up.</returns>
    [ReactiveCommand(CanExecute = nameof(_canSave))]
    private IObservable<RxVoid> Save()
    {
        Error = null;
        var pages = new List<int>();
        if (!TryGetPages(pages))
        {
            SetError(LocalizedMessage.Format(UiText, "Type pages between 1 and {0}, such as 1-3, 7.", _pageCount));
            return Signal.Return(RxVoid.Default);
        }

        if (SelectedFormat.IsRaster && (Dpi < PageFileExportOptions.MinimumDpi || Dpi > PageFileExportOptions.MaximumDpi))
        {
            SetError(LocalizedMessage.Format(UiText, "Choose a resolution between {0} and {1} dots to the inch.", PageFileExportOptions.MinimumDpi, PageFileExportOptions.MaximumDpi));
            return Signal.Return(RxVoid.Default);
        }

        return SaveInteraction.Handle(SuggestedName).ToSignal()
            .SwitchMap(path => string.IsNullOrEmpty(path) ? Signal.Return(RxVoid.Default) : Export(path, pages));
    }

    /// <summary>Writes the chosen pages, showing progress and how the run ended.</summary>
    /// <param name="path">The path the person chose.</param>
    /// <param name="pages">The zero based pages.</param>
    /// <returns>A signal that ends when the pages are written, refused or stopped.</returns>
    private IObservable<RxVoid> Export(string path, List<int> pages)
    {
        var run = new CancellationDisposable();
        Run = run;
        IsRunning = true;
        ProgressPercent = 0;
        _summary = null;
        ResultText = string.Empty;
        SetStatus(LocalizedMessage.Get(UiText, "Exporting. This can take a while for long files."));
        return ExportAll(path, pages, run.Token)
            .Select(ShowResult)
            .Catch<RxVoid, Exception>(Failed)
            .Finally(() => EndRun(run));
    }

    /// <summary>Says why the export did not finish, or passes on a failure that is not expected.</summary>
    /// <param name="error">The failure.</param>
    /// <returns>A signal that ends for an expected failure, or fails with the same error.</returns>
    private IObservable<RxVoid> Failed(Exception error)
    {
        if (error is OperationCanceledException)
        {
            SetStatus(LocalizedMessage.Get(UiText, "Cancelled. Files finished before you cancelled stay saved."));
            return Signal.Return(RxVoid.Default);
        }

        if (!CopyFailure.IsExpected(error) && error is not ArgumentException)
        {
            return Signal.Throw<RxVoid>(error);
        }

        SetError(LocalizedMessage.Format(UiText, "Could not export: {0}", CopyFailure.Message(error)));
        SetStatus(LocalizedMessage.Get(UiText, "The export did not finish."));
        return Signal.Return(RxVoid.Default);
    }

    /// <summary>Puts the controls back once the run is over.</summary>
    /// <param name="run">The run that ended.</param>
    private void EndRun(CancellationDisposable run)
    {
        if (ReferenceEquals(Run, run))
        {
            Run = null;
        }

        IsRunning = false;
    }

    /// <summary>Writes one file, or a numbered file for each page when the format holds one page.</summary>
    /// <param name="path">The path the person chose.</param>
    /// <param name="pages">The zero based pages.</param>
    /// <param name="cancellationToken">Stops the run.</param>
    /// <returns>A cold signal giving what the files hold once every file is written or one was refused.</returns>
    private IObservable<ExportPagesSummary> ExportAll(string path, List<int> pages, CancellationToken cancellationToken)
    {
        var perPage = !SelectedFormat.AllowsSeveralPages && pages.Count > 1;
        var jobs = perPage ? pages.Count : 1;
        var totals = new ExportTotals();

        // Each file is written after the one before; the first one that is refused ends the rest.
        return LazySequence.Concat(Files(path, pages, perPage, totals, cancellationToken))
            .TakeWhile(static written => written)
            .Count()
            .Select(_ => totals.Refusal ?? new(jobs, totals.Skipped, totals.Approximated, path, null));
    }

    /// <summary>Makes the write of each file, one at a time as the caller moves along.</summary>
    /// <param name="path">The path the person chose.</param>
    /// <param name="pages">The zero based pages.</param>
    /// <param name="perPage">Whether each page goes to its own numbered file.</param>
    /// <param name="totals">What the files hold so far.</param>
    /// <param name="cancellationToken">Stops the run.</param>
    /// <returns>A cold signal per file, giving <see langword="true"/> when it was written.</returns>
    private IEnumerable<IObservable<bool>> Files(string path, List<int> pages, bool perPage, ExportTotals totals, CancellationToken cancellationToken)
    {
        var format = SelectedFormat.Format;
        var options = new PageFileExportOptions(Dpi, IncludeMarkup);
        var jobs = perPage ? pages.Count : 1;
        for (var job = 0; job < jobs; job++)
        {
            var target = perPage ? NumberedPath(path, pages[job]) : path;
            if (IsSameFile(target, _sourcePath))
            {
                totals.Refusal = ExportPagesSummary.Refused(LocalizedMessage.Get(UiText, OverwriteMessage));
                yield return Signal.Return(false);
                yield break;
            }

            var chosen = perPage ? pages.GetRange(job, 1) : pages;
            var number = job + 1;

            // Drawing a page reads and renders before the first await, so the write starts on the pool to keep the window responsive.
            yield return CopyFile.WriteSignal(
                    target,
                    TemporarySuffix,
                    stream => _exporter.Export([..chosen], format, options, stream),
                    static result => result.Written)
                .ThrowWhenCancelled(cancellationToken)
                .Select(result => Written(result, totals, number, jobs));
        }
    }

    /// <summary>Counts a written file, or records why it was refused.</summary>
    /// <param name="result">What the export did.</param>
    /// <param name="totals">What the files hold so far.</param>
    /// <param name="number">How many files are done including this one.</param>
    /// <param name="jobs">How many files there are.</param>
    /// <returns><see langword="true"/> when the file was written.</returns>
    private bool Written(PageFileExportResult result, ExportTotals totals, int number, int jobs)
    {
        if (!result.Written)
        {
            totals.Refusal = ExportPagesSummary.Refused(result.Problem is { } problem ? LocalizedMessage.Literal(problem) : LocalizedMessage.Get(UiText, "The file could not be written."));
            return false;
        }

        totals.Skipped += result.Skipped;
        totals.Approximated += result.Approximated;
        ProgressPercent = FullBar * number / jobs;
        return true;
    }

    /// <summary>Shows a finished run's summary.</summary>
    /// <param name="summary">What the run did.</param>
    /// <returns>The completion value.</returns>
    private RxVoid ShowResult(ExportPagesSummary summary)
    {
        _summary = summary;
        if (summary.Problem is not null)
        {
            SetError(summary.ProblemMessage);
            SetStatus(LocalizedMessage.Get(UiText, "The export did not finish."));
            return RxVoid.Default;
        }

        ProgressPercent = FullBar;
        SetStatus(LocalizedMessage.Get(UiText, "Done. The export is saved."));
        ResultText = ExportPagesText.Describe(summary);
        return RxVoid.Default;
    }
}
