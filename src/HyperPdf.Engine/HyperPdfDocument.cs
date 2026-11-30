// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Attachments;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Forms;
using HyperPdf.Core.Geometry;
using HyperPdf.Core.Rendering;
using HyperPdf.Core.Signatures;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.Rendering;
using ReactiveUI.Primitives;
namespace HyperPdf.Engine;

/// <summary>
/// A document opened with HyperPDF. The managed library answers every call, draws every page and holds every edit.
/// Safe to call from any thread.
/// </summary>
[DebuggerDisplay("HyperPdfDocument: {FilePath}")]
public sealed class HyperPdfDocument : IDocument, IHyperPdfGpuRenderer, IDocumentCopyWriter
{
    /// <summary>The managed document.</summary>
    private readonly PdfDocument _document;

    /// <summary>The clock chosen by the engine for this document's annotations.</summary>
    private readonly TimeProvider _annotationClock;

    /// <summary>The annotation font cache chosen by the engine, built on first use.</summary>
    private readonly Lazy<TextBoxFontState> _fontState;

    /// <summary>Allows concurrent page reads and excludes them while page structure changes.</summary>
    private readonly ReaderWriterLockSlim _pageAccess = new(LockRecursionPolicy.SupportsRecursion);

    /// <summary>Serialises edits and saves, so each edit and the caches it drops change together.</summary>
    private readonly Lock _editGate = new();

    /// <summary>The native annotation editor, once made.</summary>
    private HyperPdfAnnotations? _annotations;

    /// <summary>The attachments, read once; viewing never adds or removes them.</summary>
    private DocumentAttachment[]? _attachments;

    /// <summary>The media found, kept for as long as the library gives the same snapshot of the multimedia annotations.</summary>
    private MediaCache? _media;

    /// <summary>The signatures, read once; they cannot change while the document is open.</summary>
    private RawSignature[]? _signatures;

    /// <summary>The registered page callers and the bit that stops registration after cleanup.</summary>
    private int _pageAccessLeases;

    /// <summary>The page sizes, replaced after editing the page tree.</summary>
    private PageSize[] _pageSizes;

    /// <summary>Owns page edit history and imported document lifetimes after the first page action.</summary>
    private HyperPdfPageManager? _pageManager;

    /// <summary>The outline, read on first use.</summary>
    private OutlineNode[]? _outline;

    /// <summary>The links of each page, read on first use.</summary>
    private PageLink[]?[]? _links;

    /// <summary>The form fields of each page, read on first use and stamped with the edit version they were read at.</summary>
    private FormFieldPages? _formFields;

    /// <summary>1 once disposed.</summary>
    private int _disposed;

    /// <summary>The number of edits made since opening.</summary>
    private long _editVersion;

    /// <summary>The edit version the last successful save wrote.</summary>
    private long _savedVersion;

    /// <summary>The reusable writer report owned by this document.</summary>
    private HyperPdfLibrary.Writing.PdfSaveReport? _saveReport;

    /// <summary>The tint over fillable fields, packed by <see cref="HyperPdfFormRuntime.Pack"/> so one atomic write publishes it.</summary>
    private long _highlight = HyperPdfFormRuntime.Pack(FormHighlight.Default);

    /// <summary>How sharp pages draw, published with a single reference write.</summary>
    private RenderSharpness _sharpness = RenderSharpness.Default;

    /// <summary>The renderer, made on first use and replaced after each edit so no picture of the old page is replayed.</summary>
    private PdfPageRenderer? _renderer;

    /// <summary>The optional services, created and retained under the edit gate.</summary>
    private IDocumentFeature?[]? _featureSlots;

    /// <summary>Initializes a new instance of the <see cref="HyperPdfDocument"/> class.</summary>
    /// <param name="document">The managed document.</param>
    /// <param name="filePath">The file path.</param>
    internal HyperPdfDocument(PdfDocument document, string filePath)
        : this(document, filePath, TimeProvider.System, new Lazy<TextBoxFontState>(static () => new()))
    {
    }

    /// <summary>Initializes a new instance of the <see cref="HyperPdfDocument"/> class.</summary>
    /// <param name="document">The managed document.</param>
    /// <param name="filePath">The file path.</param>
    /// <param name="annotationClock">The clock used for annotation dates.</param>
    /// <param name="fontState">The annotation font cache shared by this engine's documents.</param>
    internal HyperPdfDocument(PdfDocument document, string filePath, TimeProvider annotationClock, Lazy<TextBoxFontState> fontState)
    {
        ArgumentNullException.ThrowIfNull(annotationClock);
        ArgumentNullException.ThrowIfNull(fontState);
        _document = document;
        _annotationClock = annotationClock;
        _fontState = fontState;
        FilePath = filePath;
        _pageSizes = new PageSize[document.PageCount];
        for (var i = 0; i < _pageSizes.Length; i++)
        {
            var page = PdfDocumentPages.GetPage(document, i);
            _pageSizes[i] = new(page.PhysicalWidth, page.PhysicalHeight);
        }
    }

    /// <inheritdoc/>
    public string FilePath { get; }

    /// <inheritdoc/>
    public int PageCount => Volatile.Read(ref _pageSizes).Length;

    /// <inheritdoc/>
    public bool IsDisposed => Volatile.Read(ref _disposed) != 0;

    /// <summary>Gets or sets the owned AnnotationState state.</summary>
    internal ref HyperPdfAnnotations? AnnotationState => ref _annotations;

    /// <summary>Gets or sets the owned Attachments state.</summary>
    internal ref DocumentAttachment[]? Attachments => ref _attachments;

    /// <summary>Gets or sets the owned Media state.</summary>
    internal ref MediaCache? Media => ref _media;

    /// <summary>Gets or sets the owned Signatures state.</summary>
    internal ref RawSignature[]? Signatures => ref _signatures;

    /// <summary>Gets the owned PageAccess state.</summary>
    internal ReaderWriterLockSlim PageAccess => _pageAccess;

    /// <summary>Gets or sets the owned PageAccessLeases state.</summary>
    internal ref int PageAccessLeases => ref _pageAccessLeases;

    /// <summary>Gets or sets the owned PageSizes state.</summary>
    internal ref PageSize[] PageSizes => ref _pageSizes;

    /// <summary>Gets or sets the owned PageManager state.</summary>
    internal ref HyperPdfPageManager? PageManager => ref _pageManager;

    /// <summary>Gets or sets the owned Outline state.</summary>
    internal ref OutlineNode[]? Outline => ref _outline;

    /// <summary>Gets or sets the owned Links state.</summary>
    internal ref PageLink[]?[]? Links => ref _links;

    /// <summary>Gets or sets the owned FormFields state.</summary>
    internal ref FormFieldPages? FormFields => ref _formFields;

    /// <summary>Gets the managed document.</summary>
    internal PdfDocument Document => _document;

    /// <summary>Gets the clock selected for this document's annotations.</summary>
    internal TimeProvider AnnotationClock => _annotationClock;

    /// <summary>Gets the annotation font cache selected by the engine.</summary>
    internal TextBoxFontState FontState => _fontState.Value;

    /// <summary>Gets the annotation font cache selected by the engine, which is built when a caller first reads its value.</summary>
    internal Lazy<TextBoxFontState> LazyFontState => _fontState;

    /// <summary>Gets the owned EditGate state.</summary>
    internal Lock EditGate => _editGate;

    /// <summary>Gets the spare writer report for this document's saves.</summary>
    internal ref HyperPdfLibrary.Writing.PdfSaveReport? SaveReport => ref _saveReport;

    /// <summary>Gets or sets the owned EditVersion state.</summary>
    internal ref long EditVersion => ref _editVersion;

    /// <summary>Gets or sets the owned SavedVersion state.</summary>
    internal ref long SavedVersion => ref _savedVersion;

    /// <summary>Gets or sets the owned Highlight state.</summary>
    internal ref long Highlight => ref _highlight;

    /// <summary>Gets or sets the owned Sharpness state.</summary>
    internal ref RenderSharpness Sharpness => ref _sharpness;

    /// <summary>Gets or sets the owned RendererState state.</summary>
    internal ref PdfPageRenderer? RendererState => ref _renderer;

    /// <summary>Gets or sets the cached feature services.</summary>
    internal ref IDocumentFeature?[]? FeatureSlots => ref _featureSlots;

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public PageSize[] GetPageSizes() => HyperPdfNavigation.GetPageSizes(this);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public PageSize GetPageSize(int page) => Volatile.Read(ref _pageSizes)[page];

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public DocumentMetadata GetMetadata() => HyperPdfNavigation.GetMetadata(this);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public string? GetPageLabel(int pageIndex) => HyperPdfNavigation.GetPageLabel(
            this,
            pageIndex);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public OutlineNode[] GetOutline() => HyperPdfNavigation.GetOutline(this);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public PageLink[] GetLinks(int pageIndex) => HyperPdfNavigation.GetLinks(
            this,
            pageIndex);

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        lock (_editGate)
        {
            try
            {
                using (HyperPdfNavigation.EnterPageWrite(this))
                {
                    _pageManager?.Dispose();
                    HyperPdfRendering.ResetRenderer(this);
                    _document.Dispose();
                }
            }
            finally
            {
                HyperPdfPageAccess.Close(_pageAccess, ref _pageAccessLeases);
            }
        }
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<RxVoid> PreparePage(int pageIndex) => HyperPdfRendering.PreparePage(this, pageIndex);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Render(in PageRenderInfo info, RenderTarget target) => HyperPdfRendering.Render(
            this,
            in info,
            target);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    bool IHyperPdfGpuRenderer.Render(in PageRenderInfo info, HyperPdfLibrary.Drawing.IPdfRenderTarget target) => HyperPdfRendering.RenderGpu(this, info, target);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Prepare(in PageRenderInfo info, CancellationToken cancellationToken) => HyperPdfRendering.Prepare(this, info, cancellationToken);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool PrepareAhead(in PageRenderInfo info, CancellationToken cancellationToken) => HyperPdfRendering.PrepareAhead(this, info, cancellationToken);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<bool> PrepareWhenReady(PageRenderInfo info) => HyperPdfRendering.PrepareWhenReady(this, info);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int GetCharacterCount(int pageIndex) => HyperPdfText.GetCharacterCount(
            this,
            pageIndex);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int GetCharacterIndexAt(int pageIndex, PagePoint point, float tolerance) => HyperPdfText.GetCharacterIndexAt(
            this,
            pageIndex,
            point,
            tolerance);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public string GetText(int pageIndex, int start, int count) => HyperPdfText.GetText(
            this,
            pageIndex,
            start,
            count);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void GetTextBounds(int pageIndex, int start, int count, List<PageRect> output) => HyperPdfText.GetTextBounds(
            this,
            pageIndex,
            start,
            count,
            output);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Find(int pageIndex, string query, SearchOptions options, List<TextMatch> output) => HyperPdfText.Find(
            this,
            pageIndex,
            query,
            options,
            output);

    /// <summary>Gets an optional feature while the document is open.</summary>
    /// <param name="featureType">The feature interface type.</param>
    /// <returns>The stable feature, or null when unsupported.</returns>
    /// <exception cref="ArgumentNullException">The feature type is null.</exception>
    /// <exception cref="ObjectDisposedException">The document is closed.</exception>
    public IDocumentFeature? GetFeature(Type featureType)
    {
        ArgumentNullException.ThrowIfNull(featureType);
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        return featureType == typeof(IDocumentCopyWriter) ? this : HyperPdfFeatureRegistry.Get(this, featureType);
    }

    /// <inheritdoc/>
    IDocument IDocumentFeature.Document => this;

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    ValueTask<bool> IDocumentCopyWriter.WriteCopyAsync(Stream destination, CancellationToken token) =>
        HyperPdfDocumentAnnotationEditing.SaveAsync(this, destination, null, token);
}
