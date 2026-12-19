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
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Engine;

/// <summary>Applies undoable page edits and owns the source documents retained by imported pages.</summary>
[DebuggerDisplay("HyperPdfPageManager: {UndoLabel}")]
internal sealed class HyperPdfPageManager : IPageManager, IDisposable
{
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
            foreach (var source in _imports)
            {
                source.Dispose();
            }

            _imports.Clear();
        }
    }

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
                    PageOperations.InsertBlank(document, pages[0], value);
                    break;
                }

            case PageEditKind.Reverse:
                {
                    PageOperations.Reverse(document, pages);
                    break;
                }
        }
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
                await PageOperations.PrepareImportAsync(path, pending, cancellationToken).ConfigureAwait(false);
            }

            await PageOperations.PrefetchAsync(_document, ReadOnlyMemory<int>.Empty, cancellationToken).ConfigureAwait(false);
            lock (_gate)
            {
                ValidateRevision(revision, cancellationToken);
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
            await PageOperations.PrepareImportAsync(file, pending, cancellationToken).ConfigureAwait(false);
            await PageOperations.PrefetchAsync(_document, ReadOnlyMemory<int>.Empty, cancellationToken).ConfigureAwait(false);
            lock (_gate)
            {
                ValidateRevision(revision, cancellationToken);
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
        PdfDocumentPageOperations.ReorderPages(_document, PageOperations.InterleavedOrder(own, added));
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

        var import = PageOperations.BuildImageImport(pictures, cancellationToken);
        var pending = new List<ImportDocument>(1) { import };
        try
        {
            await PageOperations.PrefetchAsync(import.Document, import.Pages, cancellationToken).ConfigureAwait(false);
            await PageOperations.PrefetchAsync(_document, ReadOnlyMemory<int>.Empty, cancellationToken).ConfigureAwait(false);
            lock (_gate)
            {
                ValidateRevision(revision, cancellationToken);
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
        var label = PageOperations.LabelFor(request.Kind);
        ArgumentOutOfRangeException.ThrowIfZero(request.Pages.Length, nameof(request));

        // The selection is copied into a pooled array, so the caller's memory can change while pages are read.
        var rented = ArrayPool<int>.Shared.Rent(request.Pages.Length);
        try
        {
            request.Pages.Span.CopyTo(rented);
            var pages = rented.AsMemory(0, request.Pages.Length);
            var revision = Snapshot(cancellationToken);
            await PageOperations.PrefetchAsync(_document, pages, cancellationToken).ConfigureAwait(false);
            var changes = report is null ? null : new PdfPageEditReport();
            lock (_gate)
            {
                ValidateRevision(revision, cancellationToken);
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
            await PageOperations.PrefetchAsync(_document, selected, cancellationToken).ConfigureAwait(false);
            var changes = report is null ? null : new PdfPageEditReport();
            byte[] bytes;
            lock (_gate)
            {
                ValidateRevision(revision, cancellationToken);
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
}
