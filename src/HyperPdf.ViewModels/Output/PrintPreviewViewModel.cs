// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Platform;
using HyperPdf.Core.Printing;
using HyperPdf.ViewModels.Rendering;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.Primitives.Signals;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Output;

/// <summary>
/// The print window, modelled on a browser's print preview: the sheets that will print on the left, built from the very
/// file that is printed, and a few settings on the right. Printing hands that file to the desktop's print dialog, which
/// picks the printer; Save as PDF writes it where the user chooses.
/// </summary>
[DebuggerDisplay("PrintPreviewViewModel: {Summary}")]
public sealed partial class PrintPreviewViewModel : ReactiveObject, IDisposable, ILocalisationChildren
{
    /// <summary>The most copies offered.</summary>
    private const int MaxCopies = 999;

    /// <summary>The booklet's place in <see cref="LayoutChoices"/>.</summary>
    private const int BookletLayout = 1;

    /// <summary>The first poster's place in <see cref="LayoutChoices"/>.</summary>
    private const int FirstPosterLayout = 2;

    /// <summary>The sheets across the smallest poster.</summary>
    private const int MinPosterTiles = 2;

    /// <summary>The Save as PDF destination.</summary>
    private static readonly PrintTarget SaveAsPdfTarget = new(PrintDestination.SaveAsPdf, string.Empty, "Save as PDF");

    /// <summary>The system print dialog destination.</summary>
    private static readonly PrintTarget SystemDialogTarget = new(PrintDestination.SystemDialog, string.Empty, "System print dialog");

    /// <summary>The tab being printed.</summary>
    private readonly DocumentTabViewModel _tab;

    /// <summary>The application services.</summary>
    private readonly AppServices _services;

    /// <summary>The subscriptions rebuilding the preview.</summary>
    private readonly MultipleDisposable _subscriptions;

    /// <summary>Whether the settings are valid and no build is running, so the print can be confirmed.</summary>
    private readonly IObservable<bool> _ready;

    /// <summary>The pages chosen, reused between rebuilds.</summary>
    private readonly List<int> _chosen = [];

    /// <summary>Makes a finished build replace the sheets as one step.</summary>
    private readonly Lock _show = new();

    /// <summary>Whether the reader chose the system print dialog, so listing the printers does not change the choice.</summary>
    private bool _systemDialogChosen;

    /// <summary>The retained summary message.</summary>
    private LocalizedMessage _summary;

    /// <summary>Initializes a new instance of the <see cref="PrintPreviewViewModel"/> class.</summary>
    /// <param name="tab">The tab being printed.</param>
    /// <param name="services">The application services.</param>
    public PrintPreviewViewModel(DocumentTabViewModel tab, AppServices services)
    {
        _tab = tab;
        _services = services;
        _ready = this.WhenChanged(
            static vm => vm.IsValid,
            static vm => vm.IsBuilding,
            static vm => vm.BuiltFor,
            static vm => vm.Destination,
            static (valid, building, builtFor, destination) => valid && !building && builtFor == destination);
        SelectedTarget = SystemDialogTarget;
        if (tab.PrintDefaults is { } defaults)
        {
            Copies = defaults.Copies;
            TwoSided = defaults.Duplex;
            Binding = defaults.Binding;
            Scaling = defaults.ActualSize ? PrintScaling.ActualSize : Scaling;
        }

        _subscriptions =
        [

            // The sheets go with the window.
            Scope.Create(Sheets.Clear),

            // The preview shown is open until another replaces it or the window closes: the switch releases the one
            // before, which closes its document and deletes its file unless the file was handed over to print.
            this.WhenChanged(static vm => vm.Preview).OwnLatest().SubscribeSafeErrors(ErrorTrace.Write),

            // Keeps the copies within range; the first value is the current one.
            this.WhenChanged(static vm => vm.Copies)
                .Skip(1)
                .SubscribeSafe(ClampCopies, ErrorTrace.Write),

            // Each setting change builds the preview again. Scaling changes rebuild only when the scale applies to these
            // sheets; their first value is the current one, already built by the first settings value.
            Signal.Merge(
                    this.WhenChanged(
                        static vm => vm.PageChoice,
                        static vm => vm.CustomPages,
                        static vm => vm.PagesPerSheetIndex,
                        static vm => vm.LayoutIndex,
                        static vm => vm.Paper,
                        static vm => vm.IncludeAnnotations,
                        static vm => vm.SelectedTarget,
                        static (_, _, _, _, _, _, _) => RxVoid.Default),
                    this.WhenChanged(static vm => vm.Scaling, static vm => vm.ScalePercent, static (_, _) => RxVoid.Default)
                        .Skip(1)
                        .Where(_ => ShowsScaling))
                .SwitchMap(_ => Rebuild())
                .SubscribeSafeErrors(ErrorTrace.Write),

            // The printers are listed on the pool and the default one chosen when they arrive.
            Signal.Start(_services.Platform.Printer.GetPrinters, TaskPoolSequencer.Default)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .SubscribeSafe(ShowPrinters, ErrorTrace.Write),
        ];

        // Print and the system dialog answer yes, Cancel answers no; each is a command, so the answer is their results.
        Answered = Signal.Merge(ConfirmCommand, SystemDialogCommand, CancelCommand);
    }

    /// <summary>Gets the most copies offered.</summary>
    public static int MostCopies => MaxCopies;

    /// <summary>Gets the layout choices: pages in order, a booklet, or posters of 2, 3 or 4 sheets across.</summary>
    public static IReadOnlyList<string> LayoutChoices { get; } =
    UiText.CreateChoices(["Pages in order", "Booklet (fold in half)", "Poster, 2 × 2 sheets a page", "Poster, 3 × 3 sheets a page", "Poster, 4 × 4 sheets a page"]);

    /// <summary>Gets the page choices, in the order of <see cref="PrintPageChoice"/>.</summary>
    public static IReadOnlyList<string> PageChoices { get; } = UiText.CreateChoices(["All pages", "Current page", "Pages I type"]);

    /// <summary>Gets the paper sizes, in the order of <see cref="PaperSize"/>.</summary>
    public static IReadOnlyList<string> PaperChoices { get; } = UiText.CreateChoices(["A4", "Letter", "A3", "A5", "Legal", "Tabloid"]);

    /// <summary>Gets the ways to size a page on the paper, in the order of <see cref="PrintScaling"/>.</summary>
    public static IReadOnlyList<string> ScalingChoices { get; } = UiText.CreateChoices(["Fit to the paper", "Actual size", "Shrink only pages too big", "My own scale"]);

    /// <summary>Gets the edges to turn two-sided sheets on, in the order of <see cref="DuplexBinding"/>.</summary>
    public static IReadOnlyList<string> BindingChoices { get; } = UiText.CreateChoices(["Turn on the long edge", "Turn on the short edge"]);

    /// <summary>Gets the pages per sheet as text, in the order of <see cref="PagesPerSheetChoices"/>.</summary>
    public static IReadOnlyList<string> PagesPerSheetLabels { get; } = Array.ConvertAll(SheetGrid.Choices, static pages => UiText.Format("{0} per sheet", pages));

    /// <summary>Gets the sheets that will print, as a sheet view shows them, or <see langword="null"/> before one is built.</summary>
    [Reactive]
    public partial HyperPresentation.Controls.Sheets.ISheetSource? SheetSource { get; private set; }

    /// <summary>Gets the renderer that draws the sheets.</summary>
    public HyperPresentation.Controls.Sheets.SheetRenderer SheetRenderer => _services.RenderHub.Sheets;

    /// <summary>Gets the document's file name, for the window title.</summary>
    public string FileName => _tab.FileName;

    /// <summary>Gets the destinations: the printers (the default first), Save as PDF and the system dialog.</summary>
    public ObservableCollection<PrintTarget> Targets { get; } = [SaveAsPdfTarget, SystemDialogTarget];

    /// <summary>Gets or sets the chosen destination.</summary>
    [Reactive(nameof(Destination), nameof(ShowsPaper), nameof(ShowsScaling), nameof(ShowsScalePercent))]
    public partial PrintTarget? SelectedTarget { get; set; }

    /// <summary>Gets where the print goes.</summary>
    public PrintDestination Destination => SelectedTarget?.Kind ?? PrintDestination.SaveAsPdf;

    /// <summary>Gets the job settings for the chosen printer.</summary>
    public PrintJobOptions JobOptions => new(SelectedTarget?.Name ?? string.Empty, Copies, Colour, TwoSided, Paper) { Binding = Binding };

    /// <summary>Gets or sets the number of copies sent to a printer.</summary>
    [Reactive]
    public partial int Copies { get; set; } = 1;

    /// <summary>Gets or sets a value indicating whether a printer prints in colour rather than black and white.</summary>
    [Reactive]
    public partial bool Colour { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether a printer prints on both sides of the paper.</summary>
    [Reactive]
    public partial bool TwoSided { get; set; }

    /// <summary>Gets or sets the edge used to turn sheets printed on both sides.</summary>
    [Reactive]
    public partial DuplexBinding Binding { get; set; }

    /// <summary>Gets or sets which pages print.</summary>
    [Reactive]
    public partial PrintPageChoice PageChoice { get; set; }

    /// <summary>Gets or sets the typed page ranges, used when <see cref="PageChoice"/> is custom.</summary>
    [Reactive]
    public partial string CustomPages { get; set; } = string.Empty;

    /// <summary>Gets or sets the index into <see cref="PagesPerSheetChoices"/>.</summary>
    [Reactive(nameof(ShowsPaper), nameof(ShowsScaling), nameof(ShowsScalePercent))]
    public partial int PagesPerSheetIndex { get; set; }

    /// <summary>Gets or sets the index into <see cref="LayoutChoices"/>.</summary>
    [Reactive(nameof(ShowsPaper), nameof(ShowsScaling), nameof(ShowsScalePercent))]
    public partial int LayoutIndex { get; set; }

    /// <summary>Gets a value indicating whether the paper size matters: for a printer, several pages per sheet, a booklet or a poster.</summary>
    public bool ShowsPaper => PagesPerSheetIndex > 0 || LayoutIndex > 0 || Destination == PrintDestination.Printer;

    /// <summary>Gets the choices for pages per sheet.</summary>
    public int[] PagesPerSheetChoices => SheetGrid.Choices;

    /// <summary>Gets or sets the paper used when several pages share a sheet.</summary>
    [Reactive]
    public partial PaperSize Paper { get; set; }

    /// <summary>Gets or sets how each page is sized on the paper when printing straight to a printer.</summary>
    [Reactive(nameof(ShowsScalePercent))]
    public partial PrintScaling Scaling { get; set; }

    /// <summary>Gets or sets the percentage of true size used with a custom scale.</summary>
    [Reactive]
    public partial int ScalePercent { get; set; } = PrintScale.TrueSize;

    /// <summary>Gets a value indicating whether the scaling choice matters: one page per sheet, in order, to a printer.</summary>
    public bool ShowsScaling => Destination == PrintDestination.Printer && LayoutIndex == 0 && PagesPerSheetIndex == 0;

    /// <summary>Gets a value indicating whether the custom percentage is shown.</summary>
    public bool ShowsScalePercent => ShowsScaling && Scaling == PrintScaling.Custom;

    /// <summary>Gets or sets a value indicating whether notes, highlights and drawings print.</summary>
    [Reactive]
    public partial bool IncludeAnnotations { get; set; } = true;

    /// <summary>Gets a value indicating whether the settings name pages to print.</summary>
    [Reactive]
    public partial bool IsValid { get; private set; }

    /// <summary>Gets a value indicating whether the preview is being built.</summary>
    [Reactive]
    public partial bool IsBuilding { get; private set; }

    /// <summary>Gets the destination the preview shown was built for, which decides how its pages are fitted and whether notes stay notes.</summary>
    [Reactive]
    public partial PrintDestination BuiltFor { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the preview shown is finished and was built for the chosen destination. A change of destination shows
    /// the new choice a moment before its build starts, and the file still held then is the wrong one to print.
    /// </summary>
    public bool IsReady => IsValid && !IsBuilding && BuiltFor == Destination;

    /// <summary>Gets the sheet count, or what to fix, for the top of the settings panel.</summary>
    public string Summary { get => _summary.Value ?? string.Empty; private set => SetSummary(LocalizedMessage.Literal(value)); }

    /// <summary>Gets the sheets that will print.</summary>
    public ObservableCollection<PrintPreviewPage> Sheets { get; } = [];

    /// <summary>Gets or sets the chosen sheet, kept in place when the preview is rebuilt; -1 when none is chosen.</summary>
    [Reactive]
    public partial int SelectedSheetIndex { get; set; } = -1;

    /// <summary>Gets the file that will print, once built.</summary>
    public string? PreviewPath => Preview?.Path;

    /// <summary>Gets the answer, which closes the window: <see langword="true"/> to print.</summary>
    public IObservable<bool> Answered { get; }

    /// <summary>Gets the preview shown: the file that will print and the document read from it, or <see langword="null"/> before one is built.</summary>
    [Reactive]
    internal partial PrintPreviewFile? Preview { get; private set; }

    /// <summary>Describes a sheet count.</summary>
    /// <param name="sheets">The sheets.</param>
    /// <returns>The description.</returns>
    public static string DescribeSheets(int sheets) => sheets == 1 ? UiText.Get("1 sheet") : UiText.Format("{0} sheets", sheets);

    /// <summary>Gets the layout the settings describe.</summary>
    /// <returns>The layout.</returns>
    public SheetLayout CurrentLayout()
    {
        var perSheet = SheetGrid.Choices[Math.Clamp(PagesPerSheetIndex, 0, SheetGrid.Choices.Length - 1)];
        return LayoutIndex switch
        {
            BookletLayout => new SheetLayout(1, Paper, IncludeAnnotations) { Imposition = PrintImposition.Booklet },
            >= FirstPosterLayout => new SheetLayout(1, Paper, IncludeAnnotations) { Imposition = PrintImposition.Poster, PosterTiles = LayoutIndex - FirstPosterLayout + MinPosterTiles },
            _ => new SheetLayout(perSheet, Paper, IncludeAnnotations) { FitToPaper = Destination == PrintDestination.Printer, Scaling = Scaling, ScalePercent = PrintScale.ClampPercent(ScalePercent) },
        };
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _subscriptions.Dispose();

    /// <summary>Hands over the file that will print: the preview closes and the caller deletes the file when done.</summary>
    /// <returns>The file, or <see langword="null"/> when none is ready.</returns>
    public string? TakePrintFile()
    {
        var path = Preview?.HandOver();
        ClosePreview();
        return path;
    }

    /// <inheritdoc/>
    void ILocalisationChildren.Refresh(HashSet<object> visited)
    {
        this.RaisePropertyChanged(nameof(Summary));
        LocalisationRefresh.RefreshCore(Sheets, visited);
        LocalisationRefresh.RefreshCore(_tab, visited);
        LocalisationRefresh.RefreshCore(_services, visited);
    }

    /// <summary>Deletes a file, ignoring failures.</summary>
    /// <param name="path">The file.</param>
    internal static void Delete(string? path)
    {
        if (path is null)
        {
            return;
        }

        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    /// <summary>Writes the chosen pages to a new temporary file.</summary>
    /// <param name="exporter">The document.</param>
    /// <param name="pages">The pages.</param>
    /// <param name="layout">The sheet layout.</param>
    /// <returns>The file, or <see langword="null"/> on failure.</returns>
    private static string? Build(IPageExporter exporter, int[] pages, in SheetLayout layout)
    {
        var path = Path.Combine(Path.GetTempPath(), $"hyperpdf-print-{Guid.NewGuid():N}.pdf");
        try
        {
            bool written;
            using (var stream = File.Create(path))
            {
                written = exporter.ExportPages(pages, layout, stream);
            }

            if (written)
            {
                return path;
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }

        Delete(path);
        return null;
    }

    /// <summary>Writes the sheets and hands the file to the pending owner, which deletes it if the build was replaced meanwhile.</summary>
    /// <param name="pending">Owns the file until it is shown.</param>
    /// <param name="exporter">The document.</param>
    /// <param name="pages">The pages.</param>
    /// <param name="layout">The sheet layout.</param>
    /// <returns>The completion value.</returns>
    private static RxVoid Write(PendingPrintFile pending, IPageExporter exporter, int[] pages, in SheetLayout layout)
    {
        pending.Set(Build(exporter, pages, layout));
        return RxVoid.Default;
    }

    /// <summary>Closes the window without printing.</summary>
    /// <returns>Always <see langword="false"/>.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool Cancel() => false;

    /// <summary>Confirms the print.</summary>
    /// <returns>Always <see langword="true"/>, the answer that prints.</returns>
    [ReactiveCommand(CanExecute = nameof(_ready))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool Confirm() => true;

    /// <summary>Sets the displayed message while retaining its resource identity.</summary>
    /// <param name="message">The retained message.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void SetSummary(in LocalizedMessage message) => this.RaiseAndSetIfChanged(ref _summary, message, nameof(Summary));

    /// <summary>Adds the printers to the destinations and chooses the default one, when there are any.</summary>
    /// <param name="printers">The printers.</param>
    private void ShowPrinters(List<PrinterInfo> printers)
    {
        var printer = _services.Platform.Printer;
        for (var i = 0; i < printers.Count; i++)
        {
            Targets.Insert(i, new(PrintDestination.Printer, printers[i].Name, printers[i].DisplayName));
        }

        if (_systemDialogChosen)
        {
            return;
        }

        if (printers.Count > 0 && SelectedTarget == SystemDialogTarget)
        {
            SelectedTarget = Targets[0];
        }
        else if (printers.Count == 0 && !printer.IsAvailable)
        {
            SelectedTarget = SaveAsPdfTarget;
        }
    }

    /// <summary>Skips these settings and prints the whole document from the desktop's own dialog.</summary>
    /// <returns>Always <see langword="true"/>, the answer that prints.</returns>
    [ReactiveCommand]
    private bool SystemDialog()
    {
        _systemDialogChosen = true;
        SelectedTarget = SystemDialogTarget;
        return true;
    }

    /// <summary>Keeps the number of copies between one and the most offered.</summary>
    /// <param name="copies">The copies now set.</param>
    private void ClampCopies(int copies)
    {
        var clamped = Math.Clamp(copies, 1, MaxCopies);
        if (clamped != copies)
        {
            Copies = clamped;
        }
    }

    /// <summary>Chooses the pages from the settings.</summary>
    /// <returns><see langword="true"/> when at least one page is chosen.</returns>
    private bool ChoosePages()
    {
        _chosen.Clear();
        var count = _tab.Source.PageCount;
        switch (PageChoice)
        {
            case PrintPageChoice.Current:
                {
                    _chosen.Add(Math.Clamp(_tab.CurrentPageIndex, 0, Math.Max(0, count - 1)));
                    return count > 0;
                }

            case PrintPageChoice.Custom:
                {
                    return PageRanges.TryParse(CustomPages, count, _chosen);
                }

            default:
                {
                    for (var i = 0; i < count; i++)
                    {
                        _chosen.Add(i);
                    }

                    return count > 0;
                }
        }
    }

    /// <summary>Builds the file that will print on the pool, then shows its sheets.</summary>
    /// <returns>A cold signal that completes once the sheets are shown. Unsubscribing, because a newer setting starts another build or the window closes, deletes the file built.</returns>
    private IObservable<RxVoid> Rebuild()
    {
        if (DocumentFeature<IPageExporter>.Get(_tab.TryGetDocument()) is not
            {
            } exporter || !ChoosePages())
        {
            IsValid = false;
            SetSummary(LocalizedMessage.Get(UiText, PageChoice == PrintPageChoice.Custom ? "Type pages like 1-3, 7" : "Nothing to print"));
            IsBuilding = false;
            return Signal.Return(RxVoid.Default);
        }

        IsBuilding = true;
        var pages = _chosen.ToArray();
        var layout = CurrentLayout();
        var builtFor = Destination;
        return Signal.Using(
            static () => new PendingPrintFile(),
            pending => Signal.Start(() => Write(pending, exporter, pages, layout), TaskPoolSequencer.Default)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Select(_ => Publish(pending, builtFor)));
    }

    /// <summary>Shows the sheets of a finished build, unless it was replaced.</summary>
    /// <param name="pending">Owns the built file.</param>
    /// <param name="builtFor">The destination chosen when the build started.</param>
    /// <returns>The completion value.</returns>
    private RxVoid Publish(PendingPrintFile pending, PrintDestination builtFor)
    {
        // Builds that finish on different threads must not mix their sheets: without a UI thread to run them one at a time,
        // two could add their sheets to the same list.
        lock (_show)
        {
            // A newer build replaced this one, or the window closed, and the pending file was deleted.
            if (!pending.IsDisposed)
            {
                Show(pending.Claim(), builtFor);
            }
        }

        return RxVoid.Default;
    }

    /// <summary>Shows the sheets of a finished build in place of the ones before.</summary>
    /// <param name="path">The built file, or <see langword="null"/> when the build failed.</param>
    /// <param name="builtFor">The destination chosen when the build started.</param>
    private void Show(string? path, PrintDestination builtFor)
    {
        // The build stays marked as running until the sheets, summary and validity are all set, so nobody who waits for it to end
        // sees the sheets of the build before, or none, with the new settings.
        var selected = SelectedSheetIndex;
        ClosePreview();
        if (path is null)
        {
            IsValid = false;
            SetSummary(LocalizedMessage.Get(UiText, "Could not prepare the pages"));
            IsBuilding = false;
            return;
        }

        var preview = new PrintPreviewFile(_services.Engine.Open(path, null), path);
        Preview = preview;

        // Each build is a new file, so its sheets take a new identity and never reuse the tiles drawn for the one before.
        SheetSource = new DocumentSheets(preview.Document, DocumentSource.NewTileId());
        var sizes = preview.Document.GetPageSizes();
        for (var i = 0; i < sizes.Length; i++)
        {
            Sheets.Add(new(preview.Document, i, sizes[i], LocalizedMessage.Format(UiText, "{0} of {1}", i + 1, sizes.Length)));
        }

        SelectedSheetIndex = Math.Min(selected, sizes.Length - 1);
        SetSummary(sizes.Length == 1 ? LocalizedMessage.Get(UiText, "1 sheet") : LocalizedMessage.Format(UiText, "{0} sheets", sizes.Length));
        BuiltFor = builtFor;
        IsValid = true;
        IsBuilding = false;
    }

    /// <summary>Takes the sheets away and lets the preview go, which closes its document and deletes its file unless it was handed over.</summary>
    private void ClosePreview()
    {
        if (SheetSource is { } shown)
        {
            SheetSource = null;
            _services.RenderHub.RemoveDocumentTiles(shown.Id);
        }

        Sheets.Clear();
        Preview = null;
    }

    /// <summary>The file that will print and the document read from it to show its sheets.</summary>
    /// <param name="document">The document read from the file.</param>
    /// <param name="path">The file.</param>
    [DebuggerDisplay("PrintPreviewFile: {Path}")]
    internal sealed class PrintPreviewFile(IDocument document, string path) : IDisposable
    {
        /// <summary>1 once the file was handed over to print, so it is not deleted here.</summary>
        private int _handedOver;

        /// <summary>Gets the document read from the file.</summary>
        internal IDocument Document { get; } = document;

        /// <summary>Gets the file.</summary>
        internal string Path { get; } = path;

        /// <inheritdoc/>
        public void Dispose()
        {
            Document.Dispose();
            if (Volatile.Read(ref _handedOver) == 0)
            {
                Delete(Path);
            }
        }

        /// <summary>Hands the file over to print; the caller deletes it when done.</summary>
        /// <returns>The file.</returns>
        internal string HandOver()
        {
            Volatile.Write(ref _handedOver, 1);
            return Path;
        }
    }
}
