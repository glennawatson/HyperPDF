// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Annotations;
using HyperPdf.Core.Text.Fonts;
using HyperPdf.Core.Text.Layout;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.Objects;
namespace HyperPdf.Engine;

/// <summary>
/// Owns the document's annotation caches and pending edit state. The caches, the name index and the text layout are made
/// when an edit first needs them, so writing a text layer onto a scanned page makes none of them.
/// </summary>
[DebuggerDisplay("HyperPdfAnnotations: {_unsavedChanges} unsaved changes")]
internal sealed class HyperPdfAnnotations
{
    /// <summary>The document.</summary>
    private readonly PdfDocument _document;

    /// <summary>The document's objects.</summary>
    private readonly PdfObjectStore _store;

    /// <summary>The clock chosen for this document's annotation dates.</summary>
    private readonly TimeProvider _clock;

    /// <summary>The annotation font state chosen by the engine, built when a font is first needed.</summary>
    private readonly Lazy<TextBoxFontState> _fontState;

    /// <summary>The names the editor uses that the library does not know; made on first use.</summary>
    private AnnotationNames? _names;

    /// <summary>The annotations read from each page; made on first use.</summary>
    private PageAnnotation[]?[]? _cache;

    /// <summary>The pages with removed annotations; made when one is removed.</summary>
    private HashSet<int>? _pagesWithRemoved;

    /// <summary>The text box layout; made on first use.</summary>
    private TextBoxLayout? _layout;

    /// <summary>The number of edits since opening or the last save.</summary>
    private int _unsavedChanges;

    /// <summary>The number of snapshots that have removed annotations off their pages and not yet put them back.</summary>
    private int _snapshotDepth;

    /// <summary>The author recorded on new annotations.</summary>
    private string _author = Environment.UserName;

    /// <summary>The installed fonts, or <see langword="null"/> for the system's.</summary>
    private FontCatalog? _catalog;

    /// <summary>Initializes a new instance of the <see cref="HyperPdfAnnotations"/> class.</summary>
    /// <param name="document">The document.</param>
    /// <param name="clock">The clock chosen for this document.</param>
    /// <param name="fontState">The annotation font cache chosen by the engine, built on first use.</param>
    internal HyperPdfAnnotations(PdfDocument document, TimeProvider clock, Lazy<TextBoxFontState> fontState)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(fontState);
        _document = document;
        _store = document.Objects;
        _clock = clock;
        _fontState = fontState;
    }

    /// <summary>Gets the clock used for this document's annotation modification dates.</summary>
    internal TimeProvider Clock => _clock;

    /// <summary>Gets the Gate state.</summary>
    internal Lock Gate { get; } = new();

    /// <summary>Gets the Document state.</summary>
    internal PdfDocument Document => _document;

    /// <summary>Gets the Store state.</summary>
    internal PdfObjectStore Store => _store;

    /// <summary>Gets the Names state.</summary>
    internal AnnotationNames Names => Volatile.Read(ref _names) ?? Publish(ref _names, AnnotationNames.Create(_store.Names));

    /// <summary>Gets the PagesWithRemoved state.</summary>
    internal HashSet<int> PagesWithRemoved => Volatile.Read(ref _pagesWithRemoved) ?? Publish(ref _pagesWithRemoved, []);

    /// <summary>Gets the number of pages with removed annotations, without making the set when none were removed.</summary>
    internal int RemovedPageCount => Volatile.Read(ref _pagesWithRemoved)?.Count ?? 0;

    /// <summary>Gets the Layout state.</summary>
    internal TextBoxLayout Layout => Volatile.Read(ref _layout) ?? Publish(ref _layout, new());

    /// <summary>Gets the font cache selected by the engine.</summary>
    internal TextBoxFontState FontState => _fontState.Value;

    /// <summary>Gets the font cache selected by the engine, which is built when a caller first reads its value.</summary>
    internal Lazy<TextBoxFontState> LazyFontState => _fontState;

    /// <summary>Gets a reference to the number of snapshots holding removed annotations off their pages.</summary>
    internal ref int SnapshotDepth => ref _snapshotDepth;

    /// <summary>Gets a reference to the UnsavedChanges state.</summary>
    internal ref int UnsavedChanges => ref _unsavedChanges;

    /// <summary>Gets a reference to the Author state.</summary>
    internal ref string Author => ref _author;

    /// <summary>Gets a reference to the Catalog state.</summary>
    internal ref FontCatalog? Catalog => ref _catalog;

    /// <summary>
    /// Gets the annotations cached for a page without taking the gate. A published array is never changed, so a reader keeps a
    /// consistent snapshot while an edit forgets the page.
    /// </summary>
    /// <param name="pageIndex">The page.</param>
    /// <returns>The cached annotations, or <see langword="null"/> when the page is not cached.</returns>
    internal PageAnnotation[]? TryGetCached(int pageIndex) =>
        Volatile.Read(ref _cache) is { } pages && (uint)pageIndex < (uint)pages.Length ? Volatile.Read(ref pages[pageIndex]) : null;

    /// <summary>Caches a page's annotations. The caller holds the gate, so an edit cannot forget the page between the read and this call.</summary>
    /// <param name="pageIndex">The page.</param>
    /// <param name="annotations">The annotations read from the page.</param>
    internal void SetCached(int pageIndex, PageAnnotation[] annotations)
    {
        var pages = Volatile.Read(ref _cache);
        if (pages is null || pages.Length != _document.PageCount)
        {
            pages = new PageAnnotation[]?[_document.PageCount];
            Volatile.Write(ref _cache, pages);
        }

        if ((uint)pageIndex < (uint)pages.Length)
        {
            Volatile.Write(ref pages[pageIndex], annotations);
        }
    }

    /// <summary>Forgets the cached annotations of a page, if any were cached.</summary>
    /// <param name="pageIndex">The page.</param>
    internal void ForgetPage(int pageIndex)
    {
        // The gate is re-entered by the edits that call this, and orders the forget after any read that is still filling the page.
        lock (Gate)
        {
            if (Volatile.Read(ref _cache) is { } pages && (uint)pageIndex < (uint)pages.Length)
            {
                Volatile.Write(ref pages[pageIndex], null);
            }
        }
    }

    /// <summary>Forgets every cached page and every page with removed annotations, if any were made.</summary>
    internal void ForgetPages()
    {
        lock (Gate)
        {
            Volatile.Write(ref _cache, null);
            Volatile.Read(ref _pagesWithRemoved)?.Clear();
        }
    }

    /// <summary>Stores a value made on first use, keeping another thread's copy if it won.</summary>
    /// <typeparam name="T">The value's type.</typeparam>
    /// <param name="slot">Where the value is kept.</param>
    /// <param name="created">The value just made.</param>
    /// <returns>The value that is kept.</returns>
    private static T Publish<T>(ref T? slot, T created)
        where T : class => Interlocked.CompareExchange(ref slot, created, null) ?? created;
}
