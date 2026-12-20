// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Security.Cryptography.X509Certificates;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Text.Fonts;
using HyperPdfLibrary.Drawing;
using HyperPdfLibrary.Fonts;
using HyperPdfLibrary.Objects;
using HyperPdfLibrary.Render.Managed;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Engine;

/// <summary>Opens PDF documents with the managed HyperPDF engine.</summary>
[DebuggerDisplay("HyperPdfEngine: {Name}")]
public sealed class HyperPdfEngine : IDocumentEngine, ICertificateDocumentEngine, IPictureDocumentWriter
{
    /// <summary>How far into the file the signature may appear; some writers prefix junk.</summary>
    private const int SignatureSearchLength = 1024;

    /// <summary>Initializes a new instance of the <see cref="HyperPdfEngine"/> class.</summary>
    public HyperPdfEngine()
        : this(PdfFontLoader.Load, TimeProvider.System)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="HyperPdfEngine"/> class.</summary>
    /// <param name="fontFactory">The loader for each document's fonts, or null to disable font loading.</param>
    public HyperPdfEngine(Func<PdfDictionary, PdfFont?>? fontFactory)
        : this(fontFactory, TimeProvider.System)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="HyperPdfEngine"/> class with one bounded scratch cache shared by its documents.</summary>
    /// <param name="fontFactory">The loader for each document's fonts, or null to disable font loading.</param>
    /// <param name="annotationClock">The clock used for annotation modification dates.</param>
    public HyperPdfEngine(Func<PdfDictionary, PdfFont?>? fontFactory, TimeProvider annotationClock)
        : this(fontFactory, annotationClock, new(new PdfRenderBackendRegistration().UseManaged()) { SharedScratchPools = new() })
    {
    }

    /// <summary>Initializes a new instance of the <see cref="HyperPdfEngine"/> class with drawing services.</summary>
    /// <param name="fontFactory">The loader for each document's fonts, or null to disable font loading.</param>
    /// <param name="annotationClock">The clock used for annotation modification dates.</param>
    /// <param name="drawingServices">The drawing services used for documents opened by this engine.</param>
    public HyperPdfEngine(Func<PdfDictionary, PdfFont?>? fontFactory, TimeProvider annotationClock, PdfDrawingServices drawingServices)
        : this(fontFactory, annotationClock, drawingServices, new Lazy<FontCatalog>(static () => FontCatalog.Scan(FontCatalog.SystemDirectories())))
    {
    }

    /// <summary>Initializes a new instance of the <see cref="HyperPdfEngine"/> class with drawing services and a font catalog.</summary>
    /// <param name="fontFactory">The loader for each document's fonts, or null to disable font loading.</param>
    /// <param name="annotationClock">The clock used for annotation modification dates.</param>
    /// <param name="drawingServices">The drawing services used for documents opened by this engine.</param>
    /// <param name="catalog">The installed fonts, scanned on first use.</param>
    public HyperPdfEngine(Func<PdfDictionary, PdfFont?>? fontFactory, TimeProvider annotationClock, PdfDrawingServices drawingServices, Lazy<FontCatalog> catalog)
    {
        ArgumentNullException.ThrowIfNull(annotationClock);
        ArgumentNullException.ThrowIfNull(drawingServices);
        ArgumentNullException.ThrowIfNull(catalog);
        FontFactory = fontFactory;
        AnnotationClock = annotationClock;
        DrawingServices = drawingServices;
        FontState = new(() => new TextBoxFontState(catalog));
    }

    /// <inheritdoc/>
    public string Name => "HyperPDF";

    /// <summary>Gets the font loader used for documents opened by this engine.</summary>
    internal Func<PdfDictionary, PdfFont?>? FontFactory { get; }

    /// <summary>Gets the drawing services shared by documents opened through this engine.</summary>
    internal PdfDrawingServices DrawingServices { get; }

    /// <summary>Gets the clock used for annotation dates in documents opened by this engine.</summary>
    internal TimeProvider AnnotationClock { get; }

    /// <summary>Gets the annotation font cache shared by documents opened through this engine, built on first use.</summary>
    internal Lazy<TextBoxFontState> FontState { get; }

    /// <summary>Gets the PDF file signature.</summary>
    private static ReadOnlySpan<byte> PdfSignature => "%PDF-"u8;

    /// <summary>Creates an engine with a font catalog shared with its host.</summary>
    /// <param name="catalog">The installed fonts, scanned on first use.</param>
    /// <returns>The engine.</returns>
    public static HyperPdfEngine WithFontCatalog(Lazy<FontCatalog> catalog) =>
        new(PdfFontLoader.Load, TimeProvider.System, new(new PdfRenderBackendRegistration().UseManaged() with { Fonts = new CatalogFontProvider(catalog) }) { SharedScratchPools = new() }, catalog);

    /// <inheritdoc/>
    public IObservable<RxVoid> WritePictures(PageImageSource[] images, Stream destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        return Signal.FromAsync(async token =>
        {
            await DocumentOpening.WritePicturesAsync(images, destination, token).ConfigureAwait(false);
            return RxVoid.Default;
        });
    }

    /// <inheritdoc/>
    public bool CanOpen(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        if (path.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) || PictureFiles.IsPictureFile(path))
        {
            return true;
        }

        try
        {
            using var stream = File.OpenRead(path);
            Span<byte> header = stackalloc byte[SignatureSearchLength];
            var read = stream.ReadAtLeast(header, header.Length, false);
            return header[..read].IndexOf(PdfSignature) >= 0;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <inheritdoc/>
    public IDocument Open(string path, string? password)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return DocumentOpening.OpenCore(this, Path.GetFullPath(path), password, null);
    }

    /// <summary>Opens the sample document that comes with the app, whose pages show what the page settings change.</summary>
    /// <returns>The document; the caller disposes it.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public IDocument OpenSettingsSample() => DocumentOpening.OpenSettingsSample(this);

    /// <inheritdoc/>
    public IDocument OpenWithCertificate(string path, string certificatePath, string certificatePassword)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentException.ThrowIfNullOrWhiteSpace(certificatePath);
        ArgumentNullException.ThrowIfNull(certificatePassword);
        using var certificate = DocumentOpening.LoadCertificate(DocumentOpening.ReadCertificate(certificatePath), certificatePassword);
        return DocumentOpening.OpenCore(this, Path.GetFullPath(path), null, certificate);
    }

    /// <inheritdoc/>
    public IObservable<IDocument> Load(string path, string? password)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return Signal.FromAsync(token => DocumentOpening.OpenCoreAsync(this, Path.GetFullPath(path), password, null, token).AsTask());
    }

    /// <inheritdoc/>
    public IObservable<IDocument> LoadWithCertificate(string path, string certificatePath, string certificatePassword)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentException.ThrowIfNullOrWhiteSpace(certificatePath);
        ArgumentNullException.ThrowIfNull(certificatePassword);
        return Signal.FromAsync(token => DocumentOpening.OpenWithCertificateAsync(this, path, certificatePath, certificatePassword, token).AsTask());
    }
}
