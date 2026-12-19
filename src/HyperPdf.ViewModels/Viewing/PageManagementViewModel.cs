// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using HyperPdf.Core.Documents;
using HyperPdf.ViewModels.Markup;
using HyperPdf.ViewModels.Output;
using HyperPdf.ViewModels.Rendering;
using HyperPdf.ViewModels.Sidebar;
using HyperPdfLibrary;
using HyperPresentation.Core.Reactive;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Edits, reorders, imports and extracts the pages in one open document.</summary>
[DebuggerDisplay("PageManagementViewModel: {Status}")]
public sealed partial class PageManagementViewModel : ReactiveObject, IDisposable, ILocalisationChildren
{
    /// <summary>The clockwise page rotation in degrees.</summary>
    private const int ClockwiseDegrees = 90;

    /// <summary>The step from one odd page to the next, or one even page to the next.</summary>
    private const int EveryOtherStep = 2;

    /// <summary>The counterclockwise page rotation in degrees.</summary>
    private const int CounterclockwiseDegrees = -90;

    /// <summary>The page file extension used for extracted pages.</summary>
    private const string ExtractedPagesSuffix = "-pages.pdf";

    /// <summary>The temporary extension used while extracted pages are being written.</summary>
    private const string TemporarySuffix = ".extracting";

    /// <summary>The pages of a pair when pages are shuffled in: one of the document's and one of the file's.</summary>
    private const int PairSize = 2;

    /// <summary>The number of bytes in a mebibyte.</summary>
    private const long BytesPerMebibyte = 1_048_576;

    /// <summary>The growth factor used when finding a range that fits the size limit.</summary>
    private const int SearchGrowth = 2;

    /// <summary>The owner that supplies the open document and refreshes its page layout.</summary>
    private readonly DocumentTabViewModel _owner;

    /// <summary>Cancelled when the owning tab closes, which stops an in-flight operation; its source is owned by <see cref="_subscriptions"/>.</summary>
    private readonly CancellationToken _lifetime;

    /// <summary>Owns the selection subscription.</summary>
    private readonly MultipleDisposable _subscriptions = [];

    /// <summary>Whether a page edit can run.</summary>
    private readonly IObservable<bool> _canEdit;

    /// <summary>Whether a selected page operation can run.</summary>
    private readonly IObservable<bool> _canEditSelection;

    /// <summary>Whether the selection can move earlier.</summary>
    private readonly IObservable<bool> _canMoveEarlier;

    /// <summary>Whether the selection can move later.</summary>
    private readonly IObservable<bool> _canMoveLater;

    /// <summary>Whether the selection can be deleted.</summary>
    private readonly IObservable<bool> _canDelete;

    /// <summary>Whether the selection holds enough pages to put in the opposite order.</summary>
    private readonly IObservable<bool> _canReverse;

    /// <summary>Whether an edit can be undone.</summary>
    private readonly IObservable<bool> _canUndo;

    /// <summary>Whether an edit can be redone.</summary>
    private readonly IObservable<bool> _canRedo;

    /// <summary>The page number settings, made when first asked for.</summary>
    private PageLabelsViewModel? _labels;

    /// <summary>The settings that take hidden information out of the document, made when first asked for.</summary>
    private SanitizeViewModel? _sanitize;

    /// <summary>The comparison with another document, made when first asked for.</summary>
    private CompareViewModel? _compare;

    /// <summary>Initializes a new instance of the <see cref="PageManagementViewModel"/> class.</summary>
    /// <param name="owner">The tab holding the document.</param>
    public PageManagementViewModel(DocumentTabViewModel owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        _owner = owner;

        // Closing the tab first stops an operation that is still running.
        var lifetime = new CancellationDisposable();
        _lifetime = lifetime.Token;
        _subscriptions.Add(lifetime);
        _canEdit = this.WhenChanged(static vm => vm.CanEdit);
        _canEditSelection = this.WhenChanged(static vm => vm.CanEdit, static vm => vm.SelectedPages, static (canEdit, pages) => canEdit && pages.Length > 0);
        _canMoveEarlier = this.WhenChanged(static vm => vm.CanMoveEarlier);
        _canMoveLater = this.WhenChanged(static vm => vm.CanMoveLater);
        _canDelete = this.WhenChanged(static vm => vm.CanDelete);
        _canReverse = this.WhenChanged(static vm => vm.CanEdit, static vm => vm.SelectedPages, static (canEdit, pages) => canEdit && pages.Length > 1);
        _canUndo = this.WhenChanged(static vm => vm.CanUndo);
        _canRedo = this.WhenChanged(static vm => vm.CanRedo);

        _subscriptions.Add(TabTasks.Follow(owner, TabTask.Organise, this.WhenChanged(static vm => vm.IsOrganising)));
        RefreshState();
    }

    /// <summary>Gets a number that changes each time an edit changes the page order or geometry, so the tab reads its pages again.</summary>
    [Reactive]
    public partial int StructureVersion { get; private set; }

    /// <summary>
    /// Gets or sets a value indicating whether the pages are being organised: the bar of page tools is shown and each page
    /// in the side panel has a box that adds it to, or takes it out of, the pages the tools change.
    /// </summary>
    [Reactive]
    public partial bool IsOrganising { get; set; }

    /// <summary>Gets the question that asks for the folder each chosen page is saved into as a file of its own; the answer is empty when the choice is given up.</summary>
    public Interaction<RxVoid, string?> SplitFolderInteraction { get; } = new();

    /// <summary>Gets the selected zero-based page indexes in document order.</summary>
    [Reactive(nameof(TickedPages))]
    public partial int[] SelectedPages { get; private set; } = Array.Empty<int>();

    /// <summary>Gets or sets the pages ticked in the page list, which are the selected pages.</summary>
    public IReadOnlyList<int> TickedPages
    {
        get => SelectedPages;
        set => SelectPages(value);
    }

    /// <summary>Gets a value indicating whether a page-management operation can run.</summary>
    [Reactive]
    public partial bool CanEdit { get; private set; }

    /// <summary>Gets a value indicating whether the selected pages can be deleted while keeping one page.</summary>
    [Reactive]
    public partial bool CanDelete { get; private set; }

    /// <summary>Gets a value indicating whether a change can be undone.</summary>
    [Reactive]
    public partial bool CanUndo { get; private set; }

    /// <summary>Gets a value indicating whether a change can be redone.</summary>
    [Reactive]
    public partial bool CanRedo { get; private set; }

    /// <summary>Gets a value indicating whether the selection can move earlier.</summary>
    [Reactive]
    public partial bool CanMoveEarlier { get; private set; }

    /// <summary>Gets a value indicating whether the selection can move later.</summary>
    [Reactive]
    public partial bool CanMoveLater { get; private set; }

    /// <summary>Gets a value indicating whether a page operation is in progress.</summary>
    [Reactive]
    public partial bool IsBusy { get; private set; }

    /// <summary>Gets the current page-management status.</summary>
    [Reactive]
    public partial string Status { get; private set; } = string.Empty;

    /// <summary>Gets the text for the available undo action.</summary>
    [Reactive]
    public partial string UndoText { get; private set; } = UiText.Get("Undo");

    /// <summary>Gets the text for the available redo action.</summary>
    [Reactive]
    public partial string RedoText { get; private set; } = UiText.Get("Redo");

    /// <summary>Gets the interaction asking which PDF files to insert.</summary>
    public Interaction<RxVoid, string[]> InsertInteraction { get; } = new();

    /// <summary>Gets the interaction asking which PDF files to merge at the end.</summary>
    public Interaction<RxVoid, string[]> MergeFilesInteraction { get; } = new();

    /// <summary>Gets the interaction asking which picture files to add as pages.</summary>
    public Interaction<RxVoid, string[]> InsertImagesInteraction { get; } = new();

    /// <summary>Gets the settings that number a run of pages a different way, such as i, ii, iii for the front matter.</summary>
    public PageLabelsViewModel Labels => _labels ?? Announced(_labels = new(_owner), nameof(LabelsIfMade));

    /// <summary>Gets the page numbering settings once they have been used, or <see langword="null"/> before. Reading it does not make them.</summary>
    public PageLabelsViewModel? LabelsIfMade => _labels;

    /// <summary>Gets the settings that take hidden information out of the document before it is shared.</summary>
    public SanitizeViewModel Sanitize => _sanitize ?? Announced(_sanitize = new(_owner), nameof(SanitizeIfMade));

    /// <summary>Gets the sanitising settings once they have been used, or <see langword="null"/> before. Reading it does not make them.</summary>
    public SanitizeViewModel? SanitizeIfMade => _sanitize;

    /// <summary>Gets the comparison of the open document with another file.</summary>
    public CompareViewModel Compare => _compare ?? Announced(_compare = new(_owner, _owner.Services), nameof(CompareIfMade));

    /// <summary>Gets the comparison once it has been used, or <see langword="null"/> before. Reading it does not make it.</summary>
    public CompareViewModel? CompareIfMade => _compare;

    /// <summary>Gets the interaction asking where to save the selected pages.</summary>
    public Interaction<string, string?> ExtractInteraction { get; } = new();

    /// <summary>Gets the question that asks for a page count or file size.</summary>
    public Interaction<TextPrompt, string?> SplitRuleInteraction { get; } = new();

    /// <summary>Starts or stops organising the pages. Starting with no page chosen chooses the page being read, so the tools have something to change.</summary>
    public void ToggleOrganising()
    {
        IsOrganising = !IsOrganising;
        if (IsOrganising && SelectedPages.Length == 0 && _owner.PageCount > 0)
        {
            SelectPages([Math.Clamp(_owner.CurrentPageIndex, 0, _owner.PageCount - 1)]);
        }
    }

    /// <summary>Sets the selected pages, dropping invalid indexes and sorting duplicates into document order.</summary>
    /// <param name="pages">Zero-based page indexes.</param>
    public void SelectPages(IEnumerable<int> pages)
    {
        ArgumentNullException.ThrowIfNull(pages);
        var count = _owner.PageCount;
        var indexes = new SortedSet<int>();
        foreach (var page in pages)
        {
            if ((uint)page < (uint)count)
            {
                _ = indexes.Add(page);
            }
        }

        var selected = new int[indexes.Count];
        indexes.CopyTo(selected);
        if (!SameIndexes(SelectedPages, selected))
        {
            SelectedPages = selected;
        }

        RefreshState();
    }

    /// <summary>Refreshes selection and command state after the document's page structure changes.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Refresh() => SelectPages(SelectedPages);

    /// <summary>Selects the page of the thumbnail the reader has settled on, unless the reader has picked several pages or that page is already selected.</summary>
    /// <param name="thumbnail">The thumbnail, or <see langword="null"/> when there is none.</param>
    public void Follow(ThumbnailItemViewModel? thumbnail)
    {
        if (thumbnail is not null && SelectedPages.Length <= 1 && !(SelectedPages.Length == 1 && SelectedPages[0] == thumbnail.PageIndex))
        {
            SelectPages([thumbnail.PageIndex]);
        }
    }

    /// <summary>Moves the selected pages to an index in the document after removing the selection.</summary>
    /// <param name="destination">The destination index after removal.</param>
    /// <returns>A cold signal that ends after the move.</returns>
    public IObservable<RxVoid> Move(int destination) => SelectedPages.Length == 0 || (uint)destination > (uint)(_owner.PageCount - SelectedPages.Length)
        ? Signal.Return(RxVoid.Default)
        : RunEdit(
            static (manager, request, report) => manager.Apply(request, report),
            new(PageEditKind.Move, CopySelectedPages(), destination),
            UiText.Get("Could not move pages."));

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _subscriptions.Dispose();

    /// <summary>Writes the PDF parts in order without overwriting files already in the output folder.</summary>
    /// <param name="manager">The page exporter.</param>
    /// <param name="folder">The output folder.</param>
    /// <param name="name">The base file name.</param>
    /// <param name="pageCount">The number of pages to split.</param>
    /// <param name="rule">The limit and whether it is a size in mebibytes.</param>
    /// <param name="reportProgressAsync">Shows the first page of each part before that part is written.</param>
    /// <param name="cancellationToken">Stops the export.</param>
    /// <returns>The completed and oversized file counts.</returns>
    internal static async Task<PageSplitResult> WriteSplitAsync(
        IPageManager manager,
        string folder,
        string name,
        int pageCount,
        PageSplitRule rule,
        Func<int, CancellationToken, Task>? reportProgressAsync,
        CancellationToken cancellationToken)
    {
        var written = 0;
        var oversized = 0;
        var start = 0;
        while (start < pageCount)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (reportProgressAsync is not null)
            {
                await reportProgressAsync(start + 1, cancellationToken).ConfigureAwait(false);
            }

            using var copy = new TemporaryCopy(Path.Combine(folder, $".{Guid.NewGuid():N}.tmp"));
            var count = rule.BySize
                ? await FitPartAsync(manager, copy.Stream, start, pageCount - start, rule.Limit * BytesPerMebibyte, cancellationToken).ConfigureAwait(false)
                : await WritePartAsync(manager, copy.Stream, start, Math.Min(rule.Limit, pageCount - start), cancellationToken).ConfigureAwait(false);
            if (count == 0)
            {
                count = 1;
                oversized++;
            }

            copy.MoveToAvailableName(Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"{name}-part-{written + 1}.pdf")), cancellationToken);
            start += count;
            written++;
        }

        return new(written, oversized);
    }

    /// <summary>Tells the tab that the pages' sizes or order changed by an edit made outside this view model, so it reads the page structure again.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void NotifyStructureChanged() => StructureVersion++;

    /// <summary>Stops organising the pages.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void EndOrganising() => IsOrganising = false;

    /// <summary>Determines whether two paths name the same file.</summary>
    /// <param name="first">The first path.</param>
    /// <param name="second">The second path.</param>
    /// <returns>True when both paths identify the same file.</returns>
    private static bool SamePath(string first, string second)
    {
        var comparison = OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        return string.Equals(Path.GetFullPath(first), Path.GetFullPath(second), comparison);
    }

    /// <summary>Compares two page-index selections without an iterator allocation.</summary>
    /// <param name="current">The current selection.</param>
    /// <param name="next">The proposed selection.</param>
    /// <returns>True when each index matches.</returns>
    private static bool SameIndexes(ReadOnlySpan<int> current, int[] next)
    {
        if (current.Length != next.Length)
        {
            return false;
        }

        for (var index = 0; index < next.Length; index++)
        {
            if (current[index] != next[index])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Says what a page edit or copy could not keep: separation pages and trap networks.</summary>
    /// <param name="report">The report.</param>
    /// <returns>The notice, or <see langword="null"/> when everything was kept.</returns>
    private static string? CopyNotice(PageEditReport report)
    {
        var separations = SeparationText.ChangeNotice(CollectionsMarshal.AsSpan(report.SeparationChanges));
        if (report.TrapNetworkWarnings.Count == 0)
        {
            return separations;
        }

        var traps = SaveText.TrapNetworkNotice(CollectionsMarshal.AsSpan(report.TrapNetworkWarnings));
        return separations is null ? traps : $"{separations} {traps}";
    }

    /// <summary>Copies page indexes from memory without an iterator allocation.</summary>
    /// <param name="pages">The page indexes.</param>
    /// <returns>A copy of the page indexes.</returns>
    private static int[] CopyPages(ReadOnlyMemory<int> pages)
    {
        var copy = new int[pages.Length];
        pages.Span.CopyTo(copy);
        return copy;
    }

    /// <summary>Gets a history command label.</summary>
    /// <param name="label">The edit label.</param>
    /// <param name="command">The command name, used alone when there is no edit.</param>
    /// <param name="withLabel">The command name with the edit's place in it, so each language orders the words itself.</param>
    /// <returns>The command label.</returns>
    private static string GetHistoryText(string? label, string command, string withLabel) =>
        label is null ? command : UiText.Format(withLabel, UiText.Get(label));

    /// <summary>Checks whether an operation failure can be shown as a user notice.</summary>
    /// <param name="exception">The operation failure.</param>
    /// <returns>True for expected file, parser or stale-document failures.</returns>
    private static bool IsExpectedFailure(Exception exception) => exception is
        PdfException or InvalidDataException or IOException or UnauthorizedAccessException or
        NotSupportedException or InvalidOperationException or ArgumentOutOfRangeException;

    /// <summary>Reads each picture file in order, skipping the ones that cannot be read.</summary>
    /// <param name="head">The render head that decodes pictures.</param>
    /// <param name="paths">The picture file paths.</param>
    /// <param name="cancellationToken">Stops reading between files.</param>
    /// <returns>The pictures that were read.</returns>
    private static PageImageSource[] ReadImages(IRenderHead head, string[] paths, CancellationToken cancellationToken)
    {
        var images = new List<PageImageSource>(paths.Length);
        foreach (var path in paths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (head.LoadImage(path) is { } decoded)
            {
                images.Add(new(decoded.Pixels, decoded.Width, decoded.Height));
            }
        }

        return [.. images];
    }

    /// <summary>Creates an array containing a contiguous range of page indexes.</summary>
    /// <param name="start">The first page index.</param>
    /// <param name="count">The number of indexes.</param>
    /// <returns>The page indexes.</returns>
    private static int[] CopyRange(int start, int count)
    {
        var pages = new int[count];
        for (var index = 0; index < count; index++)
        {
            pages[index] = start + index;
        }

        return pages;
    }

    /// <summary>Lists where the pages shuffled in from a file end up.</summary>
    /// <param name="own">The document's pages before.</param>
    /// <param name="added">The pages shuffled in.</param>
    /// <returns>Their indexes, lowest first.</returns>
    private static List<int> ShuffledIn(int own, int added)
    {
        var pages = new List<int>(added);
        var pairs = Math.Min(own, added);
        for (var index = 0; index < pairs; index++)
        {
            pages.Add((index * PairSize) + 1);
        }

        // The file's pages left over when the document runs out follow every other page.
        for (var index = pairs; index < added; index++)
        {
            pages.Add(own + index);
        }

        return pages;
    }

    /// <summary>Finds where each part starts: the pages the top bookmarks point at, lowest first, with the first part always starting at the first page.</summary>
    /// <param name="bookmarks">The top bookmarks.</param>
    /// <param name="pageCount">The document's pages.</param>
    /// <returns>The first page of each part.</returns>
    private static List<int> PartStarts(OutlineItemViewModel[] bookmarks, int pageCount)
    {
        var starts = new SortedSet<int> { 0 };
        foreach (var bookmark in bookmarks)
        {
            if (bookmark.Target is { Kind: LinkTargetKind.Page, PageIndex: >= 0 } target && target.PageIndex < pageCount)
            {
                _ = starts.Add(target.PageIndex);
            }
        }

        return [.. starts];
    }

    /// <summary>Finds and writes a contiguous set of pages whose finished PDF meets the size limit.</summary>
    /// <param name="manager">The page exporter.</param>
    /// <param name="stream">The reusable temporary file.</param>
    /// <param name="start">The first page index.</param>
    /// <param name="remaining">The remaining number of pages.</param>
    /// <param name="maximumBytes">The largest allowed file.</param>
    /// <param name="cancellationToken">Stops the export.</param>
    /// <returns>The number of pages, or zero if the first page alone exceeds the limit.</returns>
    private static async Task<int> FitPartAsync(IPageManager manager, Stream stream, int start, int remaining, long maximumBytes, CancellationToken cancellationToken)
    {
        var fitting = 0;
        var ceiling = remaining;
        var count = 1;
        while (true)
        {
            _ = await WritePartAsync(manager, stream, start, count, cancellationToken).ConfigureAwait(false);
            if (stream.Length <= maximumBytes)
            {
                fitting = count;
                if (count == ceiling)
                {
                    return count;
                }
            }
            else if (count == 1)
            {
                return 0;
            }
            else
            {
                ceiling = count - 1;
            }

            if (fitting == ceiling)
            {
                break;
            }

            // Grow quickly until a part is too large, then narrow the known range.
            count = ceiling == remaining
                ? (int)Math.Min((long)count * SearchGrowth, ceiling)
                : ceiling - ((ceiling - fitting - 1) / SearchGrowth);
        }

        _ = await WritePartAsync(manager, stream, start, fitting, cancellationToken).ConfigureAwait(false);
        if (stream.Length <= maximumBytes)
        {
            return fitting;
        }

        // A rewritten copy can differ in size. Keep the output and page count in sync.
        _ = await WritePartAsync(manager, stream, start, 1, cancellationToken).ConfigureAwait(false);
        return stream.Length <= maximumBytes ? 1 : 0;
    }

    /// <summary>Replaces the temporary PDF with copies of the specified pages.</summary>
    /// <param name="manager">The page exporter.</param>
    /// <param name="stream">The temporary PDF.</param>
    /// <param name="start">The first page index.</param>
    /// <param name="count">The number of pages.</param>
    /// <param name="cancellationToken">Stops the export.</param>
    /// <returns>The number of pages written.</returns>
    private static async Task<int> WritePartAsync(IPageManager manager, Stream stream, int start, int count, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        stream.SetLength(0);
        stream.Position = 0;
        _ = await manager.Extract(CopyRange(start, count), stream).ToTask(cancellationToken).ConfigureAwait(false);
        return count;
    }

    /// <inheritdoc/>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    void ILocalisationChildren.Refresh(HashSet<object> visited)
    {
        RefreshLabelsAndStatus(GetManager(), SelectedPages.Length);
        LocalisationRefresh.RefreshCore(_owner, visited);
    }

    /// <summary>Tells a binding waiting on a part that it has just been made.</summary>
    /// <typeparam name="TPart">The part's type.</typeparam>
    /// <param name="part">The new part, already in its field.</param>
    /// <param name="madeName">The property that reads the part without making it.</param>
    /// <returns>The same part.</returns>
    private TPart Announced<TPart>(TPart part, string madeName)
    {
        this.RaisePropertyChanged(madeName);
        return part;
    }

    /// <summary>Copies the selected indexes into an operation request.</summary>
    /// <returns>A copy of the page indexes.</returns>
    private int[] CopySelectedPages()
    {
        var copy = new int[SelectedPages.Length];
        for (var index = 0; index < copy.Length; index++)
        {
            copy[index] = SelectedPages[index];
        }

        return copy;
    }

    /// <summary>Deletes the selected pages.</summary>
    /// <returns>A signal that ends once the pages are deleted or the edit failed.</returns>
    [ReactiveCommand(CanExecute = nameof(_canDelete))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> Delete() => RunSelectedEdit(PageEditKind.Delete, 0, UiText.Get("Could not delete pages."));

    /// <summary>Turns the selected pages clockwise by 90 degrees.</summary>
    /// <returns>A signal that ends once the pages are turned or the edit failed.</returns>
    [ReactiveCommand(CanExecute = nameof(_canEditSelection))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> RotateClockwise() => RunSelectedEdit(PageEditKind.Rotate, ClockwiseDegrees, UiText.Get("Could not rotate pages."));

    /// <summary>Turns the selected pages counterclockwise by 90 degrees.</summary>
    /// <returns>A signal that ends once the pages are turned or the edit failed.</returns>
    [ReactiveCommand(CanExecute = nameof(_canEditSelection))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> RotateCounterclockwise() => RunSelectedEdit(PageEditKind.Rotate, CounterclockwiseDegrees, UiText.Get("Could not rotate pages."));

    /// <summary>Copies the selected pages after the last selected page.</summary>
    /// <returns>A signal that ends once the pages are copied or the edit failed.</returns>
    [ReactiveCommand(CanExecute = nameof(_canEditSelection))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> Duplicate() => RunSelectedEdit(PageEditKind.Duplicate, SelectedPages[^1] + 1, UiText.Get("Could not duplicate pages."));

    /// <summary>Selects every page of the document.</summary>
    [ReactiveCommand]
    private void SelectAll()
    {
        var pages = new int[_owner.PageCount];
        for (var i = 0; i < pages.Length; i++)
        {
            pages[i] = i;
        }

        SelectPages(pages);
    }

    /// <summary>Adds the page being read to the pages selected, so several pages can be changed at once.</summary>
    [ReactiveCommand]
    private void AddCurrentToSelection()
    {
        var current = _owner.CurrentPageIndex;
        var pages = new List<int>(SelectedPages);
        if (pages.BinarySearch(current) >= 0)
        {
            return;
        }

        pages.Add(current);
        pages.Sort();
        SelectPages(pages);
    }

    /// <summary>Moves the selected pages one position earlier.</summary>
    /// <returns>A signal that ends once the pages are moved or the edit failed.</returns>
    [ReactiveCommand(CanExecute = nameof(_canMoveEarlier))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> MoveEarlier() => Move(SelectedPages[0] - 1);

    /// <summary>Moves the selected pages one position later.</summary>
    /// <returns>A signal that ends once the pages are moved or the edit failed.</returns>
    [ReactiveCommand(CanExecute = nameof(_canMoveLater))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> MoveLater() => Move(SelectedPages[0] + 1);

    /// <summary>Asks for PDF files and inserts them after the selected pages or current page.</summary>
    /// <returns>A signal that ends once the files are inserted, the choice was given up or the edit failed.</returns>
    [ReactiveCommand(CanExecute = nameof(_canEdit))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> InsertFiles() => Run(
        manager => InsertInteraction.Handle(RxVoid.Default).ToSignal()
            .SwitchMap(paths => paths.Length > 0
                ? InsertPaths(manager, paths, SelectedPages.Length > 0 ? SelectedPages[0] : Math.Clamp(_owner.CurrentPageIndex, 0, _owner.PageCount))
                : Signal.Return(default(PageManagementOperationResult))),
        UiText.Get("Could not insert pages."),
        true);

    /// <summary>Asks for picture files and inserts each as a page after the selected pages or current page.</summary>
    /// <returns>A signal that ends once the pictures are inserted, the choice was given up or the edit failed.</returns>
    [ReactiveCommand(CanExecute = nameof(_canEdit))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> InsertImages() => Run(
        manager => InsertImagesInteraction.Handle(RxVoid.Default).ToSignal()
            .SwitchMap(paths => paths.Length == 0 ? Signal.Return(default(PageManagementOperationResult)) : InsertPictures(manager, paths)),
        UiText.Get("Could not add pictures as pages."),
        true);

    /// <summary>Asks for PDF files and appends every page to the document.</summary>
    /// <returns>A signal that ends once the files are merged, the choice was given up or the edit failed.</returns>
    [ReactiveCommand(CanExecute = nameof(_canEdit))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> MergeFiles() => Run(
        manager => MergeFilesInteraction.Handle(RxVoid.Default).ToSignal()
            .SwitchMap(paths => paths.Length > 0 ? InsertPaths(manager, paths, _owner.PageCount) : Signal.Return(default(PageManagementOperationResult))),
        UiText.Get("Could not merge pages."),
        true);

    /// <summary>Asks where to save the selected pages, then writes them as a new PDF.</summary>
    /// <returns>A signal that ends once the pages are written, the choice was given up or the edit failed.</returns>
    [ReactiveCommand(CanExecute = nameof(_canEditSelection))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> Extract() => Run(
        manager => ExtractInteraction.Handle(Path.GetFileNameWithoutExtension(_owner.FileName) + ExtractedPagesSuffix).ToSignal()
            .SwitchMap(destination => ExtractTo(manager, destination)),
        UiText.Get("Could not extract pages."),
        false);

    /// <summary>Adds a page with nothing on it after the last chosen page, or after the page being read. It is as big as the page it follows.</summary>
    /// <returns>A signal that ends once the page is added or the edit failed.</returns>
    [ReactiveCommand(CanExecute = nameof(_canEdit))]
    private IObservable<RxVoid> InsertBlankPage()
    {
        var like = SelectedPages.Length > 0 ? SelectedPages[^1] : Math.Clamp(_owner.CurrentPageIndex, 0, Math.Max(0, _owner.PageCount - 1));
        return RunEdit(static (manager, request, report) => manager.Apply(request, report), new(PageEditKind.InsertBlank, new[] { like }, like + 1), UiText.Get("Could not add a blank page."));
    }

    /// <summary>Puts the chosen pages in the opposite order, each in a place one of them had.</summary>
    /// <returns>A signal that ends once the pages are reordered or the edit failed.</returns>
    [ReactiveCommand(CanExecute = nameof(_canReverse))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> Reverse() => RunSelectedEdit(PageEditKind.Reverse, 0, UiText.Get("Could not reverse the pages."));

    /// <summary>Chooses the second, fourth and every other even page.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void SelectEven() => SelectPages(EveryOther(1));

    /// <summary>Chooses the first, third and every other odd page.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void SelectOdd() => SelectPages(EveryOther(0));

    /// <summary>Chooses one page alone, as the menu of a page in the side panel does.</summary>
    /// <param name="page">The page.</param>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void SelectOnly(ThumbnailItemViewModel page) => SelectPages([page.PageIndex]);

    /// <summary>Adds a page to the pages chosen, or takes it out when it is one of them, as the box under a page in the side panel does.</summary>
    /// <param name="page">The page.</param>
    [ReactiveCommand]
    private void TogglePage(ThumbnailItemViewModel page)
    {
        var pages = new List<int>(SelectedPages);
        var at = pages.BinarySearch(page.PageIndex);
        if (at >= 0)
        {
            pages.RemoveAt(at);
        }
        else
        {
            pages.Insert(~at, page.PageIndex);
        }

        SelectPages(pages);
    }

    /// <summary>Asks for PDF files and puts their pages in place of the chosen pages: the chosen pages go, and the files' pages take the place of the first of them.</summary>
    /// <returns>A signal that ends once the pages are replaced, the choice was given up or the edit failed.</returns>
    [ReactiveCommand(CanExecute = nameof(_canDelete))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> Replace() => Run(
        manager => InsertInteraction.Handle(RxVoid.Default).ToSignal()
            .SwitchMap(paths => paths.Length > 0 ? ReplaceWith(manager, paths) : Signal.Return(default(PageManagementOperationResult))),
        UiText.Get("Could not replace pages."),
        true);

    /// <summary>Asks for a folder and saves each chosen page there as a PDF of its own.</summary>
    /// <returns>A signal that ends once the files are written, the choice was given up or the edit failed.</returns>
    [ReactiveCommand(CanExecute = nameof(_canEditSelection))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> SplitPages() => Run(
        manager => SplitFolderInteraction.Handle(RxVoid.Default).ToSignal().SwitchMap(folder => SplitInto(manager, folder)),
        UiText.Get("Could not save the pages as separate files."),
        false);

    /// <summary>Reverts the latest page edit.</summary>
    /// <returns>A signal that ends once the edit is reverted or failed.</returns>
    [ReactiveCommand(CanExecute = nameof(_canUndo))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> Undo() => RunHistory(true);

    /// <summary>Reapplies the latest undone page edit.</summary>
    /// <returns>A signal that ends once the edit is reapplied or failed.</returns>
    [ReactiveCommand(CanExecute = nameof(_canRedo))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> Redo() => RunHistory(false);

    /// <summary>Applies an operation to the current selection.</summary>
    /// <param name="kind">The edit to apply.</param>
    /// <param name="value">The rotation or insertion destination.</param>
    /// <param name="failureMessage">The notice shown when the operation fails.</param>
    /// <returns>A cold signal that ends once the edit is made or failed.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> RunSelectedEdit(PageEditKind kind, int value, string failureMessage) => RunEdit(
        static (manager, request, report) => manager.Apply(request, report),
        new(kind, CopySelectedPages(), value),
        failureMessage);

    /// <summary>Runs an edit that carries a page request, then says what it could not keep.</summary>
    /// <param name="edit">The edit operation.</param>
    /// <param name="request">The selected pages and operation.</param>
    /// <param name="failureMessage">The notice shown when the operation fails.</param>
    /// <returns>A cold signal that ends once the edit is made or failed.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> RunEdit(
        Func<IPageManager, PageEditRequest, PageEditReport, IObservable<RxVoid>> edit,
        PageEditRequest request,
        string failureMessage) =>
        Run(
            manager =>
            {
                var oldSelection = CopyPages(request.Pages);
                var report = new PageEditReport();
                return OnPool(edit(manager, request, report))
                    .Select(_ => Edited(report, request, oldSelection));
            },
            failureMessage,
            true);

    /// <summary>Says what an edit could not keep, and how the selection follows it.</summary>
    /// <param name="report">The edit's report.</param>
    /// <param name="request">The selected pages and operation.</param>
    /// <param name="oldSelection">The pages selected before the edit.</param>
    /// <returns>The result of the operation.</returns>
    private PageManagementOperationResult Edited(PageEditReport report, PageEditRequest request, int[] oldSelection)
    {
        ShowSeparationNotice(report);
        return new(true, () => SelectionAfterEdit(request.Kind, oldSelection, request.Value) ?? Array.Empty<int>());
    }

    /// <summary>Runs an undo or redo operation.</summary>
    /// <param name="undo">Whether to undo rather than redo.</param>
    /// <returns>A cold signal that ends once the edit is reverted or failed.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> RunHistory(bool undo) => Run(
        manager => OnPool(undo ? manager.Undo() : manager.Redo())
            .Select(changed => new PageManagementOperationResult(changed, () => SelectedPages)),
        undo ? UiText.Get("Could not undo the page edit.") : UiText.Get("Could not redo the page edit."),
        true);

    /// <summary>Inserts PDF files at a page and selects the pages they added.</summary>
    /// <param name="manager">The page manager.</param>
    /// <param name="paths">The files.</param>
    /// <param name="index">Where the pages go.</param>
    /// <returns>A cold signal giving the result of the operation.</returns>
    private IObservable<PageManagementOperationResult> InsertPaths(IPageManager manager, string[] paths, int index)
    {
        var previousCount = _owner.PageCount;
        var report = new PageEditReport();

        // The library reads and rewrites the pages before its first await, so the call starts on the pool.
        return OnPool(manager.Insert(index, paths, report))
            .Select(_ => Inserted(report, index, previousCount));
    }

    /// <summary>Says what an insert could not keep, and selects the pages it added.</summary>
    /// <param name="report">The edit's report.</param>
    /// <param name="index">Where the pages went.</param>
    /// <param name="previousCount">The number of pages before the insert.</param>
    /// <returns>The result of the operation.</returns>
    private PageManagementOperationResult Inserted(PageEditReport report, int index, int previousCount)
    {
        ShowSeparationNotice(report);
        return new(true, () => CopyRange(index, Math.Max(0, _owner.PageCount - previousCount)));
    }

    /// <summary>Reads picture files on the pool and inserts each as a page.</summary>
    /// <param name="manager">The page manager.</param>
    /// <param name="paths">The picture files.</param>
    /// <returns>A cold signal giving the result of the operation.</returns>
    private IObservable<PageManagementOperationResult> InsertPictures(IPageManager manager, string[] paths)
    {
        var head = _owner.Services.Head;
        return Signal.Start(() => ReadImages(head, paths, _lifetime), TaskPoolSequencer.Default)
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .SwitchMap(images => images.Length == 0 ? NoPictures() : InsertReadPictures(manager, images, paths.Length));
    }

    /// <summary>Says none of the chosen files could be read as pictures.</summary>
    /// <returns>A signal giving an operation that changed nothing.</returns>
    private IObservable<PageManagementOperationResult> NoPictures()
    {
        _owner.SetNotice(LocalizedMessage.Get(UiText, "None of the chosen files could be read as pictures."));
        return Signal.Return(default(PageManagementOperationResult));
    }

    /// <summary>Inserts pictures that were read, one page each.</summary>
    /// <param name="manager">The page manager.</param>
    /// <param name="images">The pictures that were read.</param>
    /// <param name="chosen">How many files were chosen.</param>
    /// <returns>A cold signal giving the result of the operation.</returns>
    private IObservable<PageManagementOperationResult> InsertReadPictures(IPageManager manager, PageImageSource[] images, int chosen)
    {
        var index = SelectedPages.Length > 0 ? SelectedPages[^1] + 1 : Math.Clamp(_owner.CurrentPageIndex + 1, 0, _owner.PageCount);
        return OnPool(manager.InsertImages(index, images))
            .Select(_ => InsertedPictures(index, images.Length, chosen));
    }

    /// <summary>Says when some chosen files were skipped, and selects the pages the pictures added.</summary>
    /// <param name="index">Where the pages went.</param>
    /// <param name="inserted">How many pictures were inserted.</param>
    /// <param name="chosen">How many files were chosen.</param>
    /// <returns>The result of the operation.</returns>
    private PageManagementOperationResult InsertedPictures(int index, int inserted, int chosen)
    {
        if (inserted < chosen)
        {
            _owner.SetNotice(LocalizedMessage.Get(UiText, "Some of the chosen files could not be read as pictures and were skipped."));
        }

        return new(true, () => CopyRange(index, inserted));
    }

    /// <summary>Lists every other page of the document.</summary>
    /// <param name="first">The index of the first page listed: 0 for the odd pages, 1 for the even ones.</param>
    /// <returns>The page indexes.</returns>
    private int[] EveryOther(int first)
    {
        var pages = new List<int>();
        for (var index = first; index < _owner.PageCount; index += EveryOtherStep)
        {
            pages.Add(index);
        }

        return [.. pages];
    }

    /// <summary>Takes the chosen pages out and puts the pages of PDF files where the first of them was. Each half can be undone by itself.</summary>
    /// <param name="manager">The page manager.</param>
    /// <param name="paths">The files.</param>
    /// <returns>A cold signal giving the result of the operation.</returns>
    private IObservable<PageManagementOperationResult> ReplaceWith(IPageManager manager, string[] paths)
    {
        var removed = CopySelectedPages();
        var first = removed[0];
        var countAfterRemoval = _owner.PageCount - removed.Length;
        var report = new PageEditReport();
        return OnPool(manager.Apply(new(PageEditKind.Delete, removed, 0), report))
            .SwitchMap(_ => OnPool(manager.Insert(first, paths, report)))
            .Select(_ => Inserted(report, first, countAfterRemoval));
    }

    /// <summary>Saves each chosen page as a PDF of its own in a folder, named after the document and the page's number.</summary>
    /// <param name="manager">The page manager.</param>
    /// <param name="folder">The folder, or empty when the choice was given up.</param>
    /// <returns>A cold signal giving an operation that changed nothing in the open document.</returns>
    private IObservable<PageManagementOperationResult> SplitInto(IPageManager manager, string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
        {
            return Signal.Return(default(PageManagementOperationResult));
        }

        var pages = CopySelectedPages();
        return LazySequence.Concat(SplitFiles(manager, folder, pages))
            .Count()
            .Select(written => SplitDone(written, folder));
    }

    /// <summary>Makes the writing of one file for each page, started one after another.</summary>
    /// <param name="manager">The page manager.</param>
    /// <param name="folder">The folder.</param>
    /// <param name="pages">The pages.</param>
    /// <returns>The writes, in page order.</returns>
    private IEnumerable<IObservable<bool>> SplitFiles(IPageManager manager, string folder, int[] pages)
    {
        var name = Path.GetFileNameWithoutExtension(_owner.FileName);
        foreach (var page in pages)
        {
            var one = new[] { page };
            var destination = Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"{name}-page-{page + 1}.pdf"));
            yield return CopyFile.WriteSignal(destination, TemporarySuffix, stream => manager.Extract(one, stream).Select(static _ => true), static written => written).TakeUntil(_lifetime);
        }
    }

    /// <summary>Says how many files were written and where.</summary>
    /// <param name="written">How many files were written.</param>
    /// <param name="folder">The folder.</param>
    /// <returns>An operation that changed nothing in the open document.</returns>
    private PageManagementOperationResult SplitDone(int written, string folder)
    {
        _owner.SetNotice(LocalizedMessage.Format(UiText, "Saved {0} pages as separate files in {1}.", written, folder));
        return default;
    }

    /// <summary>Writes the selected pages as a new PDF.</summary>
    /// <param name="manager">The page manager.</param>
    /// <param name="destination">Where to save, or empty when the choice was given up.</param>
    /// <returns>A cold signal giving an operation that changed nothing in the open document.</returns>
    private IObservable<PageManagementOperationResult> ExtractTo(IPageManager manager, string? destination)
    {
        if (string.IsNullOrWhiteSpace(destination))
        {
            return Signal.Return(default(PageManagementOperationResult));
        }

        if (SamePath(destination, _owner.FilePath))
        {
            _owner.SetNotice(LocalizedMessage.Get(UiText, "Choose a different file so the open document is not replaced."));
            return Signal.Return(default(PageManagementOperationResult));
        }

        var report = new PageEditReport();
        var pages = CopySelectedPages();
        return CopyFile.WriteSignal(destination, TemporarySuffix, stream => manager.Extract(pages, stream, report).Select(static _ => true), static written => written)
            .TakeUntil(_lifetime)
            .Select(_ => Extracted(report));
    }

    /// <summary>Says how many pages were extracted.</summary>
    /// <param name="report">The edit's report.</param>
    /// <returns>An operation that changed nothing in the open document.</returns>
    private PageManagementOperationResult Extracted(PageEditReport report)
    {
        _owner.SetNotice(
            CopyNotice(report) is { } separations
                ? LocalizedMessage.Format(UiText, "Extracted {0} pages. {1}", SelectedPages.Length, separations)
                : LocalizedMessage.Format(UiText, "Extracted {0} pages.", SelectedPages.Length));
        return default;
    }

    /// <summary>Runs a page manager call on the pool, gives it up when the tab closes, and brings the answer back to the interface thread.</summary>
    /// <typeparam name="TResult">What the call gives.</typeparam>
    /// <param name="call">The page manager's signal.</param>
    /// <returns>A cold signal giving the answer.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<TResult> OnPool<TResult>(IObservable<TResult> call) =>
        call
            .TakeUntil(_lifetime)
            .SubscribeOn(TaskPoolSequencer.Default)
            .ObserveOn(RxSchedulers.MainThreadScheduler);

    /// <summary>Runs one backend operation and keeps the UI state on the interface thread.</summary>
    /// <param name="operation">The operation.</param>
    /// <param name="failureMessage">The notice shown for expected file or parser failures.</param>
    /// <param name="refreshDocument">Whether a successful operation changed the open document.</param>
    /// <returns>A cold signal that ends once the operation is done or failed.</returns>
    private IObservable<RxVoid> Run(Func<IPageManager, IObservable<PageManagementOperationResult>> operation, string failureMessage, bool refreshDocument)
    {
        if (IsBusy || GetManager() is not { } manager)
        {
            RefreshState();
            return Signal.Return(RxVoid.Default);
        }

        IsBusy = true;
        RefreshState();
        return operation(manager)
            .Select(result => Applied(result, refreshDocument))
            .Catch<RxVoid, Exception>(error => Failed(error, failureMessage))
            .Finally(EndBusy);
    }

    /// <summary>Selects the pages an operation asks for, once the document changed.</summary>
    /// <param name="result">The result of the operation.</param>
    /// <param name="refreshDocument">Whether a successful operation changed the open document.</param>
    /// <returns>The completion value.</returns>
    private RxVoid Applied(PageManagementOperationResult result, bool refreshDocument)
    {
        if (result.Changed && refreshDocument)
        {
            StructureVersion++;
            if (result.SelectionAfterRefresh is { } selection)
            {
                SelectPages(selection());
            }
        }

        return RxVoid.Default;
    }

    /// <summary>Says why the operation failed, or passes on a failure that is not expected.</summary>
    /// <param name="error">The failure.</param>
    /// <param name="failureMessage">The notice shown for expected file or parser failures.</param>
    /// <returns>A signal that ends for an expected failure, or fails with the same error.</returns>
    private IObservable<RxVoid> Failed(Exception error, string failureMessage)
    {
        if (error is OperationCanceledException && _lifetime.IsCancellationRequested)
        {
            return Signal.Return(RxVoid.Default);
        }

        if (!IsExpectedFailure(error))
        {
            return Signal.Throw<RxVoid>(error);
        }

        _owner.SetNotice(LocalizedMessage.Literal($"{failureMessage} {error.Message}"));
        return Signal.Return(RxVoid.Default);
    }

    /// <summary>Lets the view model take another operation, once one is over.</summary>
    private void EndBusy()
    {
        IsBusy = false;
        RefreshState();
    }

    /// <summary>Tells the reader when an edit could not keep the colour separations of a printed page together.</summary>
    /// <param name="report">The edit's report.</param>
    private void ShowSeparationNotice(PageEditReport report)
    {
        if (CopyNotice(report) is { } notice)
        {
            _owner.SetNotice(LocalizedMessage.Literal(notice));
        }
    }

    /// <summary>Refreshes the command state and labels from the current document.</summary>
    private void RefreshState()
    {
        var manager = GetManager();
        var pageCount = _owner.PageCount;
        var selected = SelectedPages.Length;
        RefreshCommandAvailability(manager, pageCount, selected);
        RefreshLabelsAndStatus(manager, selected);
    }

    /// <summary>Refreshes the command states for the document and selection.</summary>
    /// <param name="manager">The page manager.</param>
    /// <param name="pageCount">The number of pages.</param>
    /// <param name="selected">The selected page count.</param>
    private void RefreshCommandAvailability(IPageManager? manager, int pageCount, int selected)
    {
        CanEdit = manager is not null && !IsBusy;
        RefreshDeleteAvailability(selected, pageCount);
        RefreshHistoryAvailability(manager);
        RefreshMovementAvailability(selected, pageCount);
    }

    /// <summary>Refreshes whether the selected pages can be deleted.</summary>
    /// <param name="selected">The selected page count.</param>
    /// <param name="pageCount">The number of pages.</param>
    private void RefreshDeleteAvailability(int selected, int pageCount) =>
        CanDelete = CanEdit && selected > 0 && selected < pageCount;

    /// <summary>Refreshes undo and redo command availability.</summary>
    /// <param name="manager">The page manager.</param>
    private void RefreshHistoryAvailability(IPageManager? manager)
    {
        CanUndo = CanEdit && manager?.UndoLabel is not null;
        CanRedo = CanEdit && manager?.RedoLabel is not null;
    }

    /// <summary>Refreshes whether the selected pages can move in either direction.</summary>
    /// <param name="selected">The selected page count.</param>
    /// <param name="pageCount">The number of pages.</param>
    private void RefreshMovementAvailability(int selected, int pageCount)
    {
        CanMoveEarlier = CanEdit && selected > 0 && SelectedPages[0] > 0;
        CanMoveLater = CanEdit && selected > 0 && SelectedPages[^1] < pageCount - 1;
    }

    /// <summary>Refreshes the labels and status for the document and selection.</summary>
    /// <param name="manager">The page manager.</param>
    /// <param name="selected">The selected page count.</param>
    private void RefreshLabelsAndStatus(IPageManager? manager, int selected)
    {
        UndoText = GetHistoryText(manager?.UndoLabel, UiText.Get("Undo"), "Undo {0}");
        RedoText = GetHistoryText(manager?.RedoLabel, UiText.Get("Redo"), "Redo {0}");
        Status = GetStatus(manager, selected);
    }

    /// <summary>Gets the current status for the document, activity and selection.</summary>
    /// <param name="manager">The page manager.</param>
    /// <param name="selected">The selected page count.</param>
    /// <returns>The status text.</returns>
    private string GetStatus(IPageManager? manager, int selected)
    {
        if (manager is null)
        {
            return UiText.Get("Page management requires the HyperPDF engine.");
        }

        if (IsBusy)
        {
            return UiText.Get("Updating pages…");
        }

        if (selected == 0)
        {
            return UiText.Get("Select one or more pages.");
        }

        return UiText.Format("{0} {1} selected.", selected, (selected == 1 ? UiText.Get("page") : UiText.Get("pages")));
    }

    /// <summary>Gets the selection to show after a page edit.</summary>
    /// <param name="kind">The page edit.</param>
    /// <param name="pages">The original selection.</param>
    /// <param name="value">The edit's destination or rotation.</param>
    /// <returns>The updated page indexes.</returns>
    private int[]? SelectionAfterEdit(PageEditKind kind, int[] pages, int value) => kind switch
    {
        PageEditKind.Rotate or PageEditKind.Reverse => pages,
        PageEditKind.InsertBlank => [value],
        PageEditKind.Duplicate or PageEditKind.Move => CopyRange(value, pages.Length),
        PageEditKind.Delete => [Math.Min(pages[0], Math.Max(0, _owner.PageCount - 1))],
        _ => null,
    };

    /// <summary>Gets a manager exposed by the current open document.</summary>
    /// <returns>The page manager, or null when page management is unavailable.</returns>
    private IPageManager? GetManager() => DocumentFeature<IPageManagementSource>.Get(_owner.TryGetDocument()) is { } source ? source.PageManager : null;

    /// <summary>Asks for a PDF and shuffles its pages in among the document's: the document's first page, the file's first, and on.</summary>
    /// <returns>A signal that ends once the pages are in, the choice was given up or the edit failed.</returns>
    [ReactiveCommand(CanExecute = nameof(_canEdit))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> Interleave() => Run(
        manager => InsertInteraction.Handle(RxVoid.Default).ToSignal()
            .SwitchMap(paths => paths.Length > 0 ? InterleaveWith(manager, paths[0]) : Signal.Return(default(PageManagementOperationResult))),
        UiText.Get("Could not shuffle the pages in."),
        true);

    /// <summary>Asks for a folder and saves the document there in parts, each starting at a top bookmark's page.</summary>
    /// <returns>A signal that ends once the files are written, the choice was given up or the edit failed.</returns>
    [ReactiveCommand(CanExecute = nameof(_canEdit))]
    private IObservable<RxVoid> SplitAtBookmarks()
    {
        if (!_owner.HasOutline)
        {
            _owner.SetNotice(LocalizedMessage.Get(UiText, "This document has no bookmarks to split it at."));
            return Signal.Return(RxVoid.Default);
        }

        return Run(
            manager => SplitFolderInteraction.Handle(RxVoid.Default).ToSignal().SwitchMap(folder => SplitIntoParts(manager, folder)),
            UiText.Get("Could not save the parts as separate files."),
            false);
    }

    /// <summary>Shuffles a file's pages in and selects them.</summary>
    /// <param name="manager">The page manager.</param>
    /// <param name="path">The file.</param>
    /// <returns>A cold signal giving the result of the operation.</returns>
    private IObservable<PageManagementOperationResult> InterleaveWith(IPageManager manager, string path)
    {
        var own = _owner.PageCount;
        var report = new PageEditReport();
        return OnPool(manager.Interleave(path, report)).Select(_ => Interleaved(report, own));
    }

    /// <summary>Says what the copy could not keep and selects the pages shuffled in.</summary>
    /// <param name="report">What the copy could not keep.</param>
    /// <param name="own">The document's pages before.</param>
    /// <returns>The result of the operation.</returns>
    private PageManagementOperationResult Interleaved(PageEditReport report, int own)
    {
        ShowSeparationNotice(report);
        return new(true, () => ShuffledIn(own, Math.Max(0, _owner.PageCount - own)));
    }

    /// <summary>Saves each part of the document as a PDF of its own in a folder, named after the document and the part's number.</summary>
    /// <param name="manager">The page manager.</param>
    /// <param name="folder">The folder, or empty when the choice was given up.</param>
    /// <returns>A cold signal giving an operation that changed nothing in the open document.</returns>
    private IObservable<PageManagementOperationResult> SplitIntoParts(IPageManager manager, string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
        {
            return Signal.Return(default(PageManagementOperationResult));
        }

        var starts = PartStarts(_owner.Outline, _owner.PageCount);
        return LazySequence.Concat(PartFiles(manager, folder, starts))
            .Count()
            .Select(written => PartsDone(written, folder));
    }

    /// <summary>Makes the writing of one file for each part, started one after another.</summary>
    /// <param name="manager">The page manager.</param>
    /// <param name="folder">The folder.</param>
    /// <param name="starts">The first page of each part.</param>
    /// <returns>The writes, in part order.</returns>
    private IEnumerable<IObservable<bool>> PartFiles(IPageManager manager, string folder, List<int> starts)
    {
        var name = Path.GetFileNameWithoutExtension(_owner.FileName);
        for (var part = 0; part < starts.Count; part++)
        {
            var end = part + 1 < starts.Count ? starts[part + 1] : _owner.PageCount;
            var pages = CopyRange(starts[part], end - starts[part]);
            var destination = Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"{name}-part-{part + 1}.pdf"));
            yield return CopyFile.WriteSignal(destination, TemporarySuffix, stream => manager.Extract(pages, stream).Select(static _ => true), static written => written).TakeUntil(_lifetime);
        }
    }

    /// <summary>Says how many parts were written and where.</summary>
    /// <param name="written">How many files were written.</param>
    /// <param name="folder">The folder.</param>
    /// <returns>An operation that changed nothing in the open document.</returns>
    private PageManagementOperationResult PartsDone(int written, string folder)
    {
        _owner.SetNotice(LocalizedMessage.Format(UiText, "Saved the document as {0} parts in {1}, each starting at a bookmark.", written, folder));
        return default;
    }

    /// <summary>Asks how many pages should go into each part.</summary>
    /// <returns>A signal that completes when the choice or export ends.</returns>
    [ReactiveCommand(CanExecute = nameof(_canEdit))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> SplitByPageCount() => SplitByRule(
        new(UiText.Get("Split by Page Count"), UiText.Get("Pages per file"), "10", UiText.Get("Choose Folder"), false),
        false);

    /// <summary>Asks for the maximum actual size of each PDF part.</summary>
    /// <returns>A signal that completes when the choice or export ends.</returns>
    [ReactiveCommand(CanExecute = nameof(_canEdit))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> SplitByFileSize() => SplitByRule(
        new(UiText.Get("Split by File Size"), UiText.Get("Maximum size per file in MiB"), "10", UiText.Get("Choose Folder"), false),
        true);

    /// <summary>Asks for the rule and destination, then saves the parts.</summary>
    /// <param name="prompt">The question shown before choosing a folder.</param>
    /// <param name="bySize">Whether the value is a size in mebibytes.</param>
    /// <returns>A signal that completes when the choice or export ends.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> SplitByRule(TextPrompt prompt, bool bySize) => Run(
        manager => SplitRuleInteraction.Handle(prompt).ToSignal().SwitchMap(text => ChooseSplitFolder(manager, text, bySize)),
        UiText.Get("Could not save the PDF parts. Check the destination for parts already saved."),
        false);

    /// <summary>Validates the requested limit and asks for the output folder.</summary>
    /// <param name="manager">The page exporter.</param>
    /// <param name="text">The entered limit.</param>
    /// <param name="bySize">Whether the limit is a size in mebibytes.</param>
    /// <returns>The outcome of the export.</returns>
    private IObservable<PageManagementOperationResult> ChooseSplitFolder(IPageManager manager, string? text, bool bySize)
    {
        if (text is null)
        {
            return Signal.Return(default(PageManagementOperationResult));
        }

        if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.CurrentCulture, out var limit) || limit < 1)
        {
            _owner.SetNotice(LocalizedMessage.Get(UiText, "Enter a whole number greater than zero."));
            return Signal.Return(default(PageManagementOperationResult));
        }

        var name = Path.GetFileNameWithoutExtension(_owner.FileName);
        var total = _owner.PageCount;
        Task ReportProgressAsync(int page, CancellationToken token) =>
            Signal.Return(page).ObserveOn(RxSchedulers.MainThreadScheduler).Do(value => ReportSplitProgress(value, total)).ToTask(token);

        return SplitFolderInteraction.Handle(RxVoid.Default).ToSignal()
            .SwitchMap(folder => string.IsNullOrWhiteSpace(folder)
                ? Signal.Return(default(PageManagementOperationResult))
                : Signal.FromAsync(token => WriteSplitAsync(manager, folder, name, total, new(limit, bySize), ReportProgressAsync, token), _owner.LifetimeToken)
                    .SubscribeOn(TaskPoolSequencer.Default)
                    .TakeUntil(_lifetime)
                    .ObserveOn(RxSchedulers.MainThreadScheduler)
                    .Select(result => DescribeSplit(result, folder))
                    .Catch<PageManagementOperationResult, Exception>(ReportSplitError));
    }

    /// <summary>Shows the next page being written in the viewer and the page list.</summary>
    /// <param name="page">The first page of the current part.</param>
    /// <param name="total">The total number of pages.</param>
    private void ReportSplitProgress(int page, int total)
    {
        if (!IsBusy)
        {
            return;
        }

        Status = UiText.Format("Saving a PDF part starting at page {0} of {1}…", page, total);
        _owner.SetNotice(LocalizedMessage.Literal(Status));
    }

    /// <summary>Shows a plain message for an expected split failure.</summary>
    /// <param name="error">The cause of the failure.</param>
    /// <returns>The outcome of the split.</returns>
    private IObservable<PageManagementOperationResult> ReportSplitError(Exception error)
    {
        if (!IsExpectedFailure(error))
        {
            return Signal.Throw<PageManagementOperationResult>(error);
        }

        ErrorTrace.Write(error);
        _owner.SetNotice(LocalizedMessage.Get(UiText, "Could not save the PDF parts. Check the destination for parts already saved."));
        return Signal.Return(default(PageManagementOperationResult));
    }

    /// <summary>Reports the saved parts and any pages over the limit.</summary>
    /// <param name="result">The completed split.</param>
    /// <param name="folder">The output folder.</param>
    /// <returns>An operation that leaves the open document as it was.</returns>
    private PageManagementOperationResult DescribeSplit(PageSplitResult result, string folder)
    {
        _owner.SetNotice(result.Oversized == 0
            ? LocalizedMessage.Format(UiText, "Saved {0} PDF parts in {1}.", result.Written, folder)
            : LocalizedMessage.Format(UiText, "Saved {0} PDF parts in {1}. Saved {2} pages over the limit as individual files.", result.Written, folder, result.Oversized));
        return default;
    }

    /// <summary>The limit for each PDF part.</summary>
    /// <param name="Limit">The page count or size in mebibytes.</param>
    /// <param name="BySize">Whether the limit is a file size.</param>
    [System.Diagnostics.DebuggerDisplay("PageSplitRule: {Limit}, by size {BySize}")]
    internal readonly record struct PageSplitRule(int Limit, bool BySize);

    /// <summary>The output of splitting a PDF.</summary>
    /// <param name="Written">The number of parts saved.</param>
    /// <param name="Oversized">How many pages had to be saved over the limit.</param>
    [System.Diagnostics.DebuggerDisplay("PageSplitResult: {Written} written, {Oversized} oversized")]
    internal readonly record struct PageSplitResult(int Written, int Oversized);
}
