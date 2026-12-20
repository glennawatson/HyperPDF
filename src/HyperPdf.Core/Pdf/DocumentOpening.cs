// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using HyperPdf.Core;
using HyperPdf.Core.Documents;
using HyperPdfLibrary;
using HyperPdfLibrary.Creation;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.IO;
using HyperPdfLibrary.Security;

namespace HyperPdf.Engine;

/// <summary>Opens files as documents, and says in plain words why one could not be opened.</summary>
internal static class DocumentOpening
{
    /// <summary>The /Filter name of Adobe's ADEPT security handler, whose licence HyperPDF can check.</summary>
    private const string AdeptHandler = "EBX_HANDLER";

    /// <summary>The embedded sample document, which is also its name.</summary>
    private const string SettingsSampleResource = "HyperPdf.Engine.Samples.settings-sample.pdf";

    /// <summary>Opens the sample document embedded in the app, whose pages show what the page settings change.</summary>
    /// <param name="self">The engine's font and drawing services.</param>
    /// <returns>The opened document.</returns>
    internal static HyperPdfDocument OpenSettingsSample(HyperPdfEngine self)
    {
        using var packed = Required.Value(typeof(DocumentOpening).Assembly.GetManifestResourceStream(SettingsSampleResource));
        var file = new byte[packed.Length];
        packed.ReadExactly(file);
        var document = PdfDocumentReader.OpenWith(file, new PdfOpenOptions { FontFactory = self.FontFactory, DrawingServices = self.DrawingServices });
        return CreateOpened(document, SettingsSampleResource, self.AnnotationClock, self.FontState);
    }

    /// <summary>Maps a library error to the viewer's open error.</summary>
    /// <param name="exception">The library exception.</param>
    /// <param name="path">The file path.</param>
    /// <returns>The viewer exception.</returns>
    internal static DocumentOpenException CreateOpenException(PdfException exception, string path) => exception.Error switch
    {
        PdfError.Format => new(DocumentOpenError.Format, $"The file '{path}' is not a valid PDF document."),
        PdfError.Password => new(DocumentOpenError.Password, "The document is password protected."),
        PdfError.Security => new(DocumentOpenError.Security, exception.Message),
        PdfError.Certificate => new(DocumentOpenError.Certificate, exception.Message),
        PdfError.File or PdfError.Unknown when exception.InnerException is IOException or UnauthorizedAccessException =>
            new(DocumentOpenError.File, $"The file '{path}' could not be found or read."),
        _ => new(DocumentOpenError.Unknown, $"The document '{path}' could not be opened."),
    };

    /// <summary>Reads the certificate file with cancellable I/O, then opens the document with it.</summary>
    /// <param name="self">The engine.</param>
    /// <param name="path">The document path.</param>
    /// <param name="certificatePath">The certificate file path.</param>
    /// <param name="certificatePassword">The certificate file password.</param>
    /// <param name="cancellationToken">Cancels the open.</param>
    /// <returns>The opened document.</returns>
    internal static async ValueTask<IDocument> OpenWithCertificateAsync(HyperPdfEngine self, string path, string certificatePath, string certificatePassword, CancellationToken cancellationToken)
    {
        byte[] bytes;
        try
        {
            bytes = await File.ReadAllBytesAsync(certificatePath, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error) when (IsUnreadable(error))
        {
            throw CertificateFileError(certificatePath);
        }

        using var certificate = LoadCertificate(bytes, certificatePassword);
        return await OpenCoreAsync(self, Path.GetFullPath(path), null, certificate, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Opens a file with either a password or a recipient certificate.</summary>
    /// <param name="self">The engine's font and drawing services.</param>
    /// <param name="fullPath">The absolute PDF path.</param>
    /// <param name="password">The document password, or null.</param>
    /// <param name="certificate">The recipient certificate, or null.</param>
    /// <returns>The opened document.</returns>
    internal static HyperPdfDocument OpenCore(HyperPdfEngine self, string fullPath, string? password, X509Certificate2? certificate)
    {
        if (PictureFiles.IsPictureFile(fullPath))
        {
            return OpenPictureCore(self, fullPath);
        }

        PdfDocument document;
        try
        {
            // External writers can truncate an open file; mapped reads can then terminate the process before reload.
            document = PdfDocumentReader.OpenWith(
                fullPath,
                new() { Password = password, Certificate = certificate, Source = PdfSourceKind.Stream, FontFactory = self.FontFactory, DrawingServices = self.DrawingServices });
        }
        catch (PdfException ex)
        {
            throw CreateFileOpenException(ex, fullPath, CancellationToken.None);
        }

        return CreateOpened(document, fullPath, self.AnnotationClock, self.FontState);
    }

    /// <summary>Opens through an asynchronous file source without retaining the open token on the document.</summary>
    /// <param name="self">The engine's font and drawing services.</param>
    /// <param name="fullPath">The absolute PDF path.</param>
    /// <param name="password">The password, if needed.</param>
    /// <param name="certificate">The recipient certificate, if needed.</param>
    /// <param name="cancellationToken">Cancels I/O and parsing during the open.</param>
    /// <returns>The opened document.</returns>
    /// <exception cref="DocumentOpenException">The PDF cannot be opened.</exception>
    /// <exception cref="OperationCanceledException">The open was cancelled.</exception>
    internal static async ValueTask<IDocument> OpenCoreAsync(
        HyperPdfEngine self,
        string fullPath,
        string? password,
        X509Certificate2? certificate,
        CancellationToken cancellationToken)
    {
        if (PictureFiles.IsPictureFile(fullPath))
        {
            return await OpenPictureCoreAsync(self, fullPath, cancellationToken).ConfigureAwait(false);
        }

        PdfDocument document;
        try
        {
            document = await PdfDocumentReader.OpenWithAsync(
                fullPath,
                new PdfOpenOptions { Password = password, Certificate = certificate, Source = PdfSourceKind.Stream, FontFactory = self.FontFactory, DrawingServices = self.DrawingServices },
                cancellationToken,
                CancellationToken.None).ConfigureAwait(false);
        }
        catch (PdfException ex)
        {
            throw CreateFileOpenException(ex, fullPath, cancellationToken);
        }

        if (cancellationToken.IsCancellationRequested)
        {
            document.Dispose();
            cancellationToken.ThrowIfCancellationRequested();
        }

        return CreateOpened(document, fullPath, self.AnnotationClock, self.FontState);
    }

    /// <summary>Reads a PKCS #12 file for a synchronous open.</summary>
    /// <param name="path">The certificate path.</param>
    /// <returns>The file bytes.</returns>
    internal static byte[] ReadCertificate(string path)
    {
        try
        {
            return File.ReadAllBytes(path);
        }
        catch (Exception error) when (IsUnreadable(error))
        {
            throw CertificateFileError(path);
        }
    }

    /// <summary>Imports a recipient's private key for the duration of an open.</summary>
    /// <param name="bytes">The PKCS #12 bytes, cleared after import.</param>
    /// <param name="password">The file password.</param>
    /// <returns>The certificate with its private key.</returns>
    /// <exception cref="DocumentOpenException">The file cannot be unlocked or has no private key.</exception>
    internal static X509Certificate2 LoadCertificate(byte[] bytes, string password)
    {
        try
        {
            // macOS uses a temporary keychain for PKCS #12 private keys and rejects EphemeralKeySet.
            var keyStorage = OperatingSystem.IsMacOS() ? X509KeyStorageFlags.DefaultKeySet : X509KeyStorageFlags.EphemeralKeySet;
            var certificate = X509CertificateLoader.LoadPkcs12(bytes, password, keyStorage);
            if (certificate.HasPrivateKey)
            {
                return certificate;
            }

            certificate.Dispose();
            throw new DocumentOpenException(DocumentOpenError.Certificate, "This certificate has no private key.");
        }
        catch (CryptographicException)
        {
            throw new DocumentOpenException(DocumentOpenError.Certificate, "The certificate password is wrong, or the file is not a PKCS #12 certificate.");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    /// <summary>Builds the picture PDF and writes it to the stream.</summary>
    /// <param name="images">The pictures, at least one.</param>
    /// <param name="destination">The stream receiving the PDF.</param>
    /// <param name="cancellationToken">Cancels building the pages and writing.</param>
    /// <returns>A task completing after the file is written.</returns>
    internal static async ValueTask WritePicturesAsync(PageImageSource[] images, Stream destination, CancellationToken cancellationToken)
    {
        var bytes = HyperPdfPictureDocuments.Create(images, cancellationToken);
        await destination.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Checks an unsupported security handler for a signed ADEPT licence without opening any pages.</summary>
    /// <param name="exception">The library's original open error.</param>
    /// <param name="path">The local PDF path.</param>
    /// <param name="cancellationToken">Cancels licence inspection.</param>
    /// <returns>The error to show when the PDF stays closed.</returns>
    private static DocumentOpenException CreateFileOpenException(PdfException exception, string path, CancellationToken cancellationToken)
    {
        if (exception.SecurityHandler is not { } handler)
        {
            return CreateOpenException(exception, path);
        }

        if (!string.Equals(handler, AdeptHandler, StringComparison.Ordinal))
        {
            return new(
                DocumentOpenError.Security,
                UiText.Format("This PDF is protected by {0}, which HyperPDF cannot open. Open it in the reader its provider recommends.", handler));
        }

        try
        {
            _ = PdfAdeptLicense.Read(path, cancellationToken);
        }
        catch (PdfException error) when (error.Error == PdfError.Security && !string.Equals(error.Message, "This PDF has no ADEPT encryption dictionary.", StringComparison.Ordinal))
        {
            return new(DocumentOpenError.Security, UiText.Get("The ADEPT licence could not be verified. No protected pages were opened."));
        }
        catch (Exception error) when (error is PdfException or IOException or UnauthorizedAccessException)
        {
            return CreateOpenException(exception, path);
        }

        return new(
            DocumentOpenError.Security,
            UiText.Get("The ADEPT licence was verified. HyperPDF cannot open protected pages yet. Open this PDF in a reader approved by your provider."));
    }

    /// <summary>Opens a picture file as a one page document.</summary>
    /// <param name="self">The engine's font and drawing services.</param>
    /// <param name="fullPath">The absolute picture path.</param>
    /// <returns>The opened document.</returns>
    /// <exception cref="DocumentOpenException">The picture cannot be read.</exception>
    private static HyperPdfDocument OpenPictureCore(HyperPdfEngine self, string fullPath)
    {
        byte[] file;
        try
        {
            file = File.ReadAllBytes(fullPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new DocumentOpenException(DocumentOpenError.File, $"The file '{fullPath}' could not be found or read.");
        }

        return OpenPictureBytes(self, fullPath, file, CancellationToken.None);
    }

    /// <summary>Opens a picture file as a one page document with asynchronous file reads.</summary>
    /// <param name="self">The engine's font and drawing services.</param>
    /// <param name="fullPath">The absolute picture path.</param>
    /// <param name="cancellationToken">Cancels the read and the conversion.</param>
    /// <returns>The opened document.</returns>
    /// <exception cref="DocumentOpenException">The picture cannot be read.</exception>
    /// <exception cref="OperationCanceledException">The open was cancelled.</exception>
    private static async ValueTask<IDocument> OpenPictureCoreAsync(HyperPdfEngine self, string fullPath, CancellationToken cancellationToken)
    {
        byte[] file;
        try
        {
            file = await File.ReadAllBytesAsync(fullPath, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new DocumentOpenException(DocumentOpenError.File, $"The file '{fullPath}' could not be found or read.");
        }

        return OpenPictureBytes(self, fullPath, file, cancellationToken);
    }

    /// <summary>Wraps a picture in a one page PDF and opens it, so the picture reads, zooms and exports like any page.</summary>
    /// <param name="self">The engine's font and drawing services.</param>
    /// <param name="fullPath">The absolute picture path, which stays the document's name.</param>
    /// <param name="file">The picture's bytes.</param>
    /// <param name="cancellationToken">Cancels the conversion.</param>
    /// <returns>The opened document.</returns>
    /// <exception cref="DocumentOpenException">The bytes are not a picture this library reads.</exception>
    private static HyperPdfDocument OpenPictureBytes(HyperPdfEngine self, string fullPath, byte[] file, CancellationToken cancellationToken)
    {
        PdfDocument document;
        try
        {
            var pdf = PdfImageDocument.FromImageFile(file, Path.GetFileName(fullPath), cancellationToken);
            document = PdfDocumentReader.OpenWith(pdf, new PdfOpenOptions { FontFactory = self.FontFactory, DrawingServices = self.DrawingServices });
        }
        catch (Exception ex) when (ex is NotSupportedException or InvalidDataException or PdfException)
        {
            throw new DocumentOpenException(DocumentOpenError.Format, $"The file '{fullPath}' is not a picture this viewer can read.");
        }

        return CreateOpened(document, fullPath, self.AnnotationClock, self.FontState);
    }

    /// <summary>Rejects a recovered PDF with no pages before giving its lifetime to the adapter.</summary>
    /// <param name="document">The opened managed document.</param>
    /// <param name="fullPath">The absolute PDF path.</param>
    /// <param name="annotationClock">The clock used for this document's annotation dates.</param>
    /// <param name="fontState">The annotation font cache chosen by this engine.</param>
    /// <returns>The document adapter.</returns>
    /// <exception cref="DocumentOpenException">The PDF contains no readable pages.</exception>
    private static HyperPdfDocument CreateOpened(PdfDocument document, string fullPath, TimeProvider annotationClock, Lazy<TextBoxFontState> fontState)
    {
        if (document.PageCount == 0)
        {
            // A file rebuilt into one with no pages has nothing to show, so say so.
            document.Dispose();
            throw new DocumentOpenException(DocumentOpenError.Format, $"The file '{fullPath}' is not a valid PDF document.");
        }

        try
        {
            return new(document, fullPath, annotationClock, fontState);
        }
        catch
        {
            document.Dispose();
            throw;
        }
    }

    /// <summary>Tells whether a failure means a certificate file could not be read.</summary>
    /// <param name="error">The failure.</param>
    /// <returns><see langword="true"/> when the path or the file is at fault.</returns>
    private static bool IsUnreadable(Exception error) => error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException;

    /// <summary>Creates the viewer error for an unreadable certificate file.</summary>
    /// <param name="path">The file path.</param>
    /// <returns>The error.</returns>
    private static DocumentOpenException CertificateFileError(string path) =>
        new(DocumentOpenError.Certificate, $"The certificate file '{path}' could not be read.");
}
