// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.Editing;
using HyperPdfLibrary.Objects;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Engine;

/// <summary>Applies undoable page edits and owns the source documents retained by imported pages.</summary>
[DebuggerDisplay("HyperPdfPageManager: {UndoLabel}")]
internal sealed class HyperPdfPageManager : IPageManager, IDisposable
{
    /// <summary>The degrees of a half turn. A page turned by anything else than a multiple of it lies on its side.</summary>
    private const int HalfTurn = 180;

    /// <summary>The pages of a pair when pages are shuffled in: one of the document's and one of the file's.</summary>
    private const int PairSize = 2;

    /// <summary>The document whose caches and saved state follow each edit.</summary>
    private readonly HyperPdfDocument _owner;

    /// <summary>The managed document.</summary>
    private readonly PdfDocument _document;

    /// <summary>The lock shared with the owner's other edits and saves.</summary>
    private readonly Lock _gate;

    /// <summary>Sources kept open while imported objects or undo records can still refer to them.</summary>
    private readonly List<PdfDocument> _imports = [];

    /// <summary>The page sizes before and after each page edit still in the history; an entry goes when the history drops its record.</summary>
    private readonly ConditionalWeakTable<PdfEditRecord, PageSizesAround> _sizes = new();

    /// <summary>The page-edit generation used to reject selections changed during asynchronous reads.</summary>
    private long _revision;

    /// <summary>Whether the manager has released its import sources.</summary>
    private bool _disposed;

    /// <summary>Initializes a new instance of the <see cref="HyperPdfPageManager"/> class.</summary>
    /// <param name="owner">The document adapter.</param>
    /// <param name="gate">The lock shared with other document edits.</param>
    internal HyperPdfPageManager(HyperPdfDocument owner, Lock gate)
    {
        _owner = owner;
        _document = owner.Document;
        _gate = gate;
    }

    /// <inheritdoc/>
    public string? UndoLabel
    {
        get
        {
            lock (_gate)
            {
                return _disposed || _owner.IsDisposed ? null : PdfDocumentEditing.GetHistory(_document).UndoLabel;
            }
        }
    }

    /// <inheritdoc/>
    public string? RedoLabel
    {
        get
        {
            lock (_gate)
            {
                return _disposed || _owner.IsDisposed ? null : PdfDocumentEditing.GetHistory(_document).RedoLabel;
            }
        }
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<RxVoid> Apply(PageEditRequest request) => Signal.FromAsync(async token =>
        {
            await ApplyCoreAsync(request, null, token).ConfigureAwait(false);
            return RxVoid.Default;
        });

    /// <inheritdoc/>
    public IObservable<RxVoid> Apply(PageEditRequest request, PageEditReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return Signal.FromAsync(async token =>
        {
            await ApplyCoreAsync(request, report, token).ConfigureAwait(false);
            return RxVoid.Default;
        });
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<RxVoid> Insert(int index, string[] files) => Signal.FromAsync(async token =>
        {
            await InsertCoreAsync(index, files, null, token).ConfigureAwait(false);
            return RxVoid.Default;
        });

    /// <inheritdoc/>
    public IObservable<RxVoid> Insert(int index, string[] files, PageEditReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return Signal.FromAsync(async token =>
        {
            await InsertCoreAsync(index, files, report, token).ConfigureAwait(false);
            return RxVoid.Default;
        });
    }

    /// <inheritdoc/>
    public IObservable<RxVoid> Interleave(string file, PageEditReport report)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(report);
        return Signal.FromAsync(async token =>
        {
            await InterleaveCoreAsync(file, report, token).ConfigureAwait(false);
            return RxVoid.Default;
        });
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<RxVoid> InsertImages(int index, PageImageSource[] images) => Signal.FromAsync(async token =>
        {
            await InsertImagesCoreAsync(index, images, token).ConfigureAwait(false);
            return RxVoid.Default;
        });

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<RxVoid> Extract(ReadOnlyMemory<int> pages, Stream destination) => Signal.FromAsync(async token =>
        {
            await ExtractCoreAsync(pages, destination, null, token).ConfigureAwait(false);
            return RxVoid.Default;
        });

    /// <inheritdoc/>
    public IObservable<RxVoid> Extract(ReadOnlyMemory<int> pages, Stream destination, PageEditReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return Signal.FromAsync(async token =>
        {
            await ExtractCoreAsync(pages, destination, report, token).ConfigureAwait(false);
            return RxVoid.Default;
        });
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<bool> Undo() => Signal.FromAsync(token => new ValueTask<bool>(StepHistory(true, token)).AsTask());

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<bool> Redo() => Signal.FromAsync(token => new ValueTask<bool>(StepHistory(false, token)).AsTask());

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            using var access = HyperPdfNavigation.EnterPageWrite(_owner);
            foreach (var source in _imports)
            {
                source.Dispose();
            }

            _imports.Clear();
        }
    }

    /// <summary>Gets the history label of a supported edit.</summary>
    /// <param name="kind">The requested operation.</param>
    /// <returns>The undo description.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The operation is unsupported.</exception>
    private static string LabelFor(PageEditKind kind) => kind switch
    {
        PageEditKind.Delete => "Delete pages",
        PageEditKind.Rotate => "Rotate pages",
        PageEditKind.Move => "Move pages",
        PageEditKind.Duplicate => "Duplicate pages",
        PageEditKind.InsertBlank => "Insert blank page",
        PageEditKind.Reverse => "Reverse pages",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    /// <summary>Applies a page edit inside the caller's transaction.</summary>
    /// <param name="document">The document being edited.</param>
    /// <param name="request">The operation, its frozen page selection and its turn or destination index.</param>
    /// <param name="report">Receives what a deletion or copy could not keep, or <see langword="null"/>.</param>
    /// <param name="cancellationToken">Cancels page copying.</param>
    private static void ApplyCore(PdfDocument document, in PageEditRequest request, PdfPageEditReport? report, CancellationToken cancellationToken)
    {
        var pages = request.Pages.Span;
        var value = request.Value;
        switch (request.Kind)
        {
            case PageEditKind.Delete:
                {
                    PdfDocumentPageOperations.DeletePages(document, pages, report);
                    break;
                }

            case PageEditKind.Rotate:
                {
                    PdfDocumentPageOperations.RotatePages(document, pages, value);
                    break;
                }

            case PageEditKind.Move:
                {
                    PdfDocumentPageOperations.MovePages(document, pages, value);
                    break;
                }

            case PageEditKind.Duplicate:
                {
                    PdfDocumentPageOperations.InsertPages(document, value, document, pages, report, cancellationToken);
                    break;
                }

            case PageEditKind.InsertBlank:
                {
                    InsertBlank(document, pages[0], value);
                    break;
                }

            case PageEditKind.Reverse:
                {
                    Reverse(document, pages);
                    break;
                }
        }
    }

    /// <summary>Makes the order that puts each added page after the document's page with the same number.</summary>
    /// <param name="own">The document's pages, which come first in the old order.</param>
    /// <param name="added">The added pages, which follow them in the old order.</param>
    /// <returns>For each new place, the old index of the page that goes there.</returns>
    private static int[] InterleavedOrder(int own, int added)
    {
        var order = new int[own + added];
        var pairs = Math.Min(own, added);
        for (var index = 0; index < pairs; index++)
        {
            order[index * PairSize] = index;
            order[(index * PairSize) + 1] = own + index;
        }

        // The pages of the longer one that have no partner keep their order at the end.
        var place = pairs * PairSize;
        for (var index = pairs; index < own; index++)
        {
            order[place] = index;
            place++;
        }

        for (var index = pairs; index < added; index++)
        {
            order[place] = own + index;
            place++;
        }

        return order;
    }

    /// <summary>Adds a page with nothing on it, as big as another page looks: its visible box, turned as the page is turned.</summary>
    /// <param name="document">The document being edited.</param>
    /// <param name="like">The page that gives the new page its size.</param>
    /// <param name="index">The index the new page takes.</param>
    private static void InsertBlank(PdfDocument document, int like, int index)
    {
        var page = PdfDocumentPages.GetPage(document, like);
        var box = page.CropBox;
        var sideways = page.Rotation % HalfTurn != 0;
        PdfBlankPages.InsertPage(document, index, sideways ? box.Height : box.Width, sideways ? box.Width : box.Height);
    }

    /// <summary>Puts the selected pages in the opposite order. Every other page stays where it is.</summary>
    /// <param name="document">The document being edited.</param>
    /// <param name="pages">The selected page indexes, lowest first.</param>
    private static void Reverse(PdfDocument document, ReadOnlySpan<int> pages)
    {
        var order = new int[document.PageCount];
        for (var index = 0; index < order.Length; index++)
        {
            order[index] = index;
        }

        for (var index = 0; index < pages.Length; index++)
        {
            order[pages[index]] = pages[pages.Length - 1 - index];
        }

        PdfDocumentPageOperations.ReorderPages(document, order);
    }

    /// <summary>Loads selected pages and the catalog structures that page operations carry or prune.</summary>
    /// <param name="document">The source document.</param>
    /// <param name="pages">The selected page indexes.</param>
    /// <param name="cancellationToken">Cancels loading.</param>
    /// <returns>A task completing when resources are ready.</returns>
    private static async ValueTask PrefetchAsync(PdfDocument document, ReadOnlyMemory<int> pages, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await PdfPrefetcher.PrefetchAsync(document.Objects, document.Catalog, PdfPrefetchKind.Page, cancellationToken).ConfigureAwait(false);
        await HyperPdfEditPrefetch.OutlineAsync(document, cancellationToken).ConfigureAwait(false);
        await PrefetchFormsAsync(document, cancellationToken).ConfigureAwait(false);
        _ = await PdfDocumentSeparations.GetSeparationsAsync(document, cancellationToken).ConfigureAwait(false);
        for (var index = 0; index < pages.Length; index++)
        {
            _ = await PdfDocumentPages.GetPageAsync(document, pages.Span[index], cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Loads every form-field subtree, including trees deeper than the page prefetch limit.</summary>
    /// <param name="document">The source document.</param>
    /// <param name="cancellationToken">Cancels loading.</param>
    /// <returns>A task completing when the field tree has been visited.</returns>
    private static async ValueTask PrefetchFormsAsync(PdfDocument document, CancellationToken cancellationToken)
    {
        var fields = document.Catalog.GetDictionary(KnownName.AcroForm)?.GetArray(KnownName.Fields);
        if (fields is null)
        {
            return;
        }

        var pending = new List<PdfArray> { fields };
        var visited = new HashSet<PdfDictionary>(ReferenceEqualityComparer.Instance);
        for (var index = 0; index < pending.Count; index++)
        {
            var children = pending[index];
            for (var child = 0; child < children.Count; child++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (children.GetDictionary(child) is not { } field || !visited.Add(field))
                {
                    continue;
                }

                await PdfPrefetcher.PrefetchAsync(document.Objects, field, PdfPrefetchKind.Page, cancellationToken).ConfigureAwait(false);
                if (field.GetArray(KnownName.Kids) is { } kids)
                {
                    pending.Add(kids);
                }
            }
        }
    }

    /// <summary>Opens and preloads one file, transferring ownership to the pending import list.</summary>
    /// <param name="path">The PDF path.</param>
    /// <param name="pending">The owned sources prepared so far.</param>
    /// <param name="cancellationToken">Cancels opening and resource loading.</param>
    /// <returns>A task completing after the source is ready.</returns>
    private static async ValueTask PrepareImportAsync(string path, List<ImportDocument> pending, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var source = await PdfDocumentReader.OpenAsync(path, null, cancellationToken).ConfigureAwait(false);
        try
        {
            ArgumentOutOfRangeException.ThrowIfZero(source.PageCount, nameof(path));
            var pages = new int[source.PageCount];
            for (var index = 0; index < pages.Length; index++)
            {
                pages[index] = index;
            }

            await PrefetchAsync(source, pages, cancellationToken).ConfigureAwait(false);
            pending.Add(new(source, pages));
        }
        catch
        {
            source.Dispose();
            throw;
        }
    }

    /// <summary>Makes a PDF with a page for each picture and opens it as an import covering every page.</summary>
    /// <param name="images">The pictures.</param>
    /// <param name="cancellationToken">Cancels building the pages.</param>
    /// <returns>The import, owned by the caller.</returns>
    private static ImportDocument BuildImageImport(PageImageSource[] images, CancellationToken cancellationToken)
    {
        var source = PdfDocumentReader.Open(HyperPdfPictureDocuments.Create(images, cancellationToken), null);
        var pages = new int[source.PageCount];
        for (var index = 0; index < pages.Length; index++)
        {
            pages[index] = index;
        }

        return new(source, pages);
    }

    /// <summary>Commits every prepared source as one edit and retains its objects for saving and redo.</summary>
    /// <param name="index">The first inserted page's index.</param>
    /// <param name="pending">The sources whose ownership transfers on commit.</param>
    /// <param name="report">Receives what the copy could not keep, or <see langword="null"/>.</param>
    /// <param name="cancellationToken">Cancels before committing.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void InsertPrepared(int index, List<ImportDocument> pending, PdfPageEditReport? report, CancellationToken cancellationToken) =>
        InsertPrepared(index, pending, report, "Insert pages", cancellationToken);

    /// <summary>Commits every prepared source as one edit with the given undo label and retains its objects for saving and redo.</summary>
    /// <param name="index">The first inserted page's index.</param>
    /// <param name="pending">The sources whose ownership transfers on commit.</param>
    /// <param name="report">Receives what the copy could not keep, or <see langword="null"/>.</param>
    /// <param name="label">The undo description.</param>
    /// <param name="cancellationToken">Cancels before committing.</param>
    private void InsertPrepared(int index, List<ImportDocument> pending, PdfPageEditReport? report, string label, CancellationToken cancellationToken)
    {
        _ = _imports.EnsureCapacity(checked(_imports.Count + pending.Count));
        using var transaction = HyperPdfEditTransactions.Begin(_document, label);
        foreach (var source in pending)
        {
            cancellationToken.ThrowIfCancellationRequested();
            PdfDocumentPageOperations.InsertPages(_document, index, source.Document, source.Pages, report, cancellationToken);
            index = checked(index + source.Pages.Length);
        }

        cancellationToken.ThrowIfCancellationRequested();
        transaction.Commit();
        foreach (var source in pending)
        {
            _imports.Add(source.Document);
        }

        pending.Clear();
        Changed();
    }

    /// <summary>Inserts every page of the files as one undo step.</summary>
    /// <param name="index">The first inserted page's zero-based index.</param>
    /// <param name="files">PDF files in insertion order.</param>
    /// <param name="report">Receives what the copy could not keep, or <see langword="null"/>.</param>
    /// <param name="cancellationToken">Cancels opening and importing the files.</param>
    /// <returns>A task completing after the document has changed.</returns>
    private async ValueTask InsertCoreAsync(int index, string[] files, PageEditReport? report, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(files);
        var changes = report is null ? null : new PdfPageEditReport();
        var paths = (string[])files.Clone();
        var revision = Snapshot(cancellationToken);
        lock (_gate)
        {
            ValidateRevision(revision, cancellationToken);
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(index, _document.PageCount);
        }

        if (paths.Length == 0)
        {
            return;
        }

        var pending = new List<ImportDocument>(paths.Length);
        try
        {
            foreach (var path in paths)
            {
                await PrepareImportAsync(path, pending, cancellationToken).ConfigureAwait(false);
            }

            await PrefetchAsync(_document, ReadOnlyMemory<int>.Empty, cancellationToken).ConfigureAwait(false);
            lock (_gate)
            {
                ValidateRevision(revision, cancellationToken);
                using var access = HyperPdfNavigation.EnterPageWrite(_owner);
                InsertPrepared(index, pending, changes, cancellationToken);
            }

            HyperPdfSeparations.CopyReport(changes, report);
        }
        finally
        {
            foreach (var source in pending)
            {
                source.Document.Dispose();
            }
        }
    }

    /// <summary>Adds a file's pages at the end and shuffles them in among the document's pages, as one undo step.</summary>
    /// <param name="file">The PDF whose pages go in between.</param>
    /// <param name="report">Receives what the copy could not keep.</param>
    /// <param name="cancellationToken">Cancels opening and importing the file.</param>
    /// <returns>A task completing after the document has changed.</returns>
    private async ValueTask InterleaveCoreAsync(string file, PageEditReport report, CancellationToken cancellationToken)
    {
        var changes = new PdfPageEditReport();
        var revision = Snapshot(cancellationToken);
        var pending = new List<ImportDocument>(1);
        try
        {
            await PrepareImportAsync(file, pending, cancellationToken).ConfigureAwait(false);
            await PrefetchAsync(_document, ReadOnlyMemory<int>.Empty, cancellationToken).ConfigureAwait(false);
            lock (_gate)
            {
                ValidateRevision(revision, cancellationToken);
                using var access = HyperPdfNavigation.EnterPageWrite(_owner);
                InterleavePrepared(pending, changes, cancellationToken);
            }

            HyperPdfSeparations.CopyReport(changes, report);
        }
        finally
        {
            foreach (var source in pending)
            {
                source.Document.Dispose();
            }
        }
    }

    /// <summary>Inserts a prepared file's pages at the end and shuffles them in, inside one transaction.</summary>
    /// <param name="pending">The one prepared file, whose ownership moves to the document on commit.</param>
    /// <param name="report">Receives what the copy could not keep.</param>
    /// <param name="cancellationToken">Cancels before committing.</param>
    private void InterleavePrepared(List<ImportDocument> pending, PdfPageEditReport report, CancellationToken cancellationToken)
    {
        var own = _document.PageCount;
        var added = pending[0].Pages.Length;
        _ = _imports.EnsureCapacity(checked(_imports.Count + 1));
        using var transaction = HyperPdfEditTransactions.Begin(_document, "Interleave pages");
        PdfDocumentPageOperations.InsertPages(_document, own, pending[0].Document, pending[0].Pages, report, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        PdfDocumentPageOperations.ReorderPages(_document, InterleavedOrder(own, added));
        transaction.Commit();
        _imports.Add(pending[0].Document);
        pending.Clear();
        Changed();
    }

    /// <summary>Makes a page of each picture and inserts them as one undo step.</summary>
    /// <param name="index">The first inserted page's zero-based index.</param>
    /// <param name="images">The pictures, one page each.</param>
    /// <param name="cancellationToken">Cancels building and importing the pages.</param>
    /// <returns>A task completing after the document has changed.</returns>
    private async ValueTask InsertImagesCoreAsync(int index, PageImageSource[] images, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(images);
        var pictures = (PageImageSource[])images.Clone();
        var revision = Snapshot(cancellationToken);
        lock (_gate)
        {
            ValidateRevision(revision, cancellationToken);
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(index, _document.PageCount);
        }

        if (pictures.Length == 0)
        {
            return;
        }

        var import = BuildImageImport(pictures, cancellationToken);
        var pending = new List<ImportDocument>(1) { import };
        try
        {
            await PrefetchAsync(import.Document, import.Pages, cancellationToken).ConfigureAwait(false);
            await PrefetchAsync(_document, ReadOnlyMemory<int>.Empty, cancellationToken).ConfigureAwait(false);
            lock (_gate)
            {
                ValidateRevision(revision, cancellationToken);
                using var access = HyperPdfNavigation.EnterPageWrite(_owner);
                InsertPrepared(index, pending, null, "Insert image pages", cancellationToken);
            }
        }
        finally
        {
            foreach (var source in pending)
            {
                source.Document.Dispose();
            }
        }
    }

    /// <summary>Applies a page edit as one undo step.</summary>
    /// <param name="request">The operation and zero-based indexes.</param>
    /// <param name="report">Receives what the edit could not keep, or <see langword="null"/>.</param>
    /// <param name="cancellationToken">Cancels page resource reads and the edit.</param>
    /// <returns>A task completing after the document has changed.</returns>
    private async ValueTask ApplyCoreAsync(PageEditRequest request, PageEditReport? report, CancellationToken cancellationToken)
    {
        var label = LabelFor(request.Kind);
        ArgumentOutOfRangeException.ThrowIfZero(request.Pages.Length, nameof(request));

        // The selection is copied into a pooled array, so the caller's memory can change while pages are read.
        var rented = ArrayPool<int>.Shared.Rent(request.Pages.Length);
        try
        {
            request.Pages.Span.CopyTo(rented);
            var pages = rented.AsMemory(0, request.Pages.Length);
            var revision = Snapshot(cancellationToken);
            await PrefetchAsync(_document, pages, cancellationToken).ConfigureAwait(false);
            var changes = report is null ? null : new PdfPageEditReport();
            lock (_gate)
            {
                ValidateRevision(revision, cancellationToken);
                using var access = HyperPdfNavigation.EnterPageWrite(_owner);
                using var transaction = HyperPdfEditTransactions.Begin(_document, label);
                ApplyCore(_document, new(request.Kind, pages, request.Value), changes, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                transaction.Commit();
                Changed();
            }

            HyperPdfSeparations.CopyReport(changes, report);
        }
        finally
        {
            ArrayPool<int>.Shared.Return(rented);
        }
    }

    /// <summary>Writes the selected pages to a new PDF.</summary>
    /// <param name="pages">Zero-based indexes in output order.</param>
    /// <param name="destination">The stream receiving the new PDF.</param>
    /// <param name="report">Receives what the copy could not keep, or <see langword="null"/>.</param>
    /// <param name="cancellationToken">Cancels page reads and writing.</param>
    /// <returns>A task completing after the file has been written.</returns>
    private async ValueTask ExtractCoreAsync(ReadOnlyMemory<int> pages, Stream destination, PageEditReport? report, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentOutOfRangeException.ThrowIfZero(pages.Length, nameof(pages));

        // The selection is copied into a pooled array, so the caller's memory can change while pages are read.
        var rented = ArrayPool<int>.Shared.Rent(pages.Length);
        try
        {
            pages.Span.CopyTo(rented);
            var selected = rented.AsMemory(0, pages.Length);
            var revision = Snapshot(cancellationToken);
            await PrefetchAsync(_document, selected, cancellationToken).ConfigureAwait(false);
            var changes = report is null ? null : new PdfPageEditReport();
            byte[] bytes;
            lock (_gate)
            {
                ValidateRevision(revision, cancellationToken);
                using var access = HyperPdfNavigation.EnterPageWrite(_owner);
                bytes = PdfDocumentPageOperations.ExtractPages(_document, selected.Span, changes, cancellationToken);
            }

            await destination.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
            HyperPdfSeparations.CopyReport(changes, report);
        }
        finally
        {
            ArrayPool<int>.Shared.Return(rented);
        }
    }

    /// <summary>Captures the page generation while checking lifetime and cancellation.</summary>
    /// <param name="cancellationToken">Cancels before loading.</param>
    /// <returns>The current page generation.</returns>
    private long Snapshot(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();
            return _revision;
        }
    }

    /// <summary>Rejects page selections made stale while resources were loading.</summary>
    /// <param name="revision">The generation before loading.</param>
    /// <param name="cancellationToken">Cancels before editing.</param>
    /// <exception cref="InvalidOperationException">The selection became stale while loading.</exception>
    private void ValidateRevision(long revision, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        cancellationToken.ThrowIfCancellationRequested();
        if (_revision != revision)
        {
            throw new InvalidOperationException("The pages changed while preparing this action. Select the pages again.");
        }
    }

    /// <summary>Applies a history step under the document's shared edit lock.</summary>
    /// <param name="undo">Whether to revert rather than reapply.</param>
    /// <param name="cancellationToken">Cancels before changing history.</param>
    /// <returns>Whether a history entry was applied.</returns>
    private bool StepHistory(bool undo, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();
            using var access = HyperPdfNavigation.EnterPageWrite(_owner);
            var history = PdfDocumentEditing.GetHistory(_document);
            var record = undo ? history.NextUndo : history.NextRedo;
            var changed = HyperPdfEditTransactions.Step(_document, undo);
            if (changed)
            {
                // The history puts back exactly the pages it had at that point, so their sizes are the ones kept then.
                var sizes = KeptSizes(record, undo);
                _revision++;
                HyperPdfNavigation.PagesEdited(_owner, PdfCacheScopes.All, sizes);
            }

            return changed;
        }
    }

    /// <summary>Gets the page sizes kept for a history step.</summary>
    /// <param name="record">The record undone or redone, or <see langword="null"/>.</param>
    /// <param name="undo">Whether it is undone.</param>
    /// <returns>The sizes it puts back, or <see langword="null"/> when none were kept.</returns>
    private PageSize[]? KeptSizes(PdfEditRecord? record, bool undo)
    {
        if (record is null || !_sizes.TryGetValue(record, out var kept))
        {
            return null;
        }

        return undo ? kept.Before : kept.After;
    }

    /// <summary>Publishes a committed edit to the adapter's page caches and unsaved state, and keeps the page sizes before and after it for undo and redo.</summary>
    private void Changed()
    {
        var before = Volatile.Read(ref _owner.PageSizes);
        _revision++;
        HyperPdfNavigation.PagesEdited(_owner);
        if (PdfDocumentEditing.GetHistory(_document).NextUndo is { } record)
        {
            _sizes.AddOrUpdate(record, new(before, Volatile.Read(ref _owner.PageSizes)));
        }
    }

    /// <summary>Rejects operations after either owner has been disposed.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed || _owner.IsDisposed, this);

    /// <summary>A prepared source whose lifetime transfers when insertion commits.</summary>
    /// <param name="Document">The source kept open for its imported objects.</param>
    /// <param name="Pages">Its pages in insertion order.</param>
    [DebuggerDisplay("ImportDocument: {Pages.Length} pages")]
    private sealed record ImportDocument(PdfDocument Document, int[] Pages);

    /// <summary>The page sizes before and after a page edit; published arrays are never written to, so they can be published again.</summary>
    /// <param name="Before">The sizes before the edit, which its undo puts back.</param>
    /// <param name="After">The sizes after it, which its redo puts back.</param>
    [DebuggerDisplay("PageSizesAround: {Before.Length} to {After.Length} pages")]
    private sealed record PageSizesAround(PageSize[] Before, PageSize[] After);
}
