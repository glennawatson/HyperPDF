// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdfLibrary;

namespace HyperPdf.Engine.Tests;

/// <summary>Tests that each way a document fails to open gives the reader its own reason.</summary>
public sealed class DocumentOpeningTests
{
    /// <summary>The file that does not open.</summary>
    private const string FilePath = "broken.pdf";

    /// <summary>What the library says went wrong.</summary>
    private const string Reason = "The reason";

    /// <summary>The library's failures keep their kind, and only the ones a reader can act on keep the library's words.</summary>
    /// <param name="error">The library's failure.</param>
    /// <param name="kind">The app's failure.</param>
    /// <param name="message">What the reader is told.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(PdfError.Format, DocumentOpenError.Format, "The file 'broken.pdf' is not a valid PDF document.")]
    [Arguments(PdfError.Password, DocumentOpenError.Password, "The document is password protected.")]
    [Arguments(PdfError.Security, DocumentOpenError.Security, Reason)]
    [Arguments(PdfError.Certificate, DocumentOpenError.Certificate, Reason)]
    [Arguments(PdfError.Unknown, DocumentOpenError.Unknown, "The document 'broken.pdf' could not be opened.")]
    public async Task EachFailureHasItsReason(PdfError error, DocumentOpenError kind, string message)
    {
        var failure = DocumentOpening.CreateOpenException(new(error, Reason), FilePath);

        await Assert.That(failure.Error).IsEqualTo(kind);
        await Assert.That(failure.Message).IsEqualTo(message);
    }

    /// <summary>A failure to read the disk is told as a missing file.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task AFileThatCannotBeReadSaysSo()
    {
        var failure = DocumentOpening.CreateOpenException(new(Reason, new UnauthorizedAccessException()), FilePath);

        await Assert.That(failure.Error).IsEqualTo(DocumentOpenError.File);
        await Assert.That(failure.Message).IsEqualTo("The file 'broken.pdf' could not be found or read.");
    }

    /// <summary>A certificate file that is missing, or whose path is no path, is named.</summary>
    /// <param name="path">The certificate file.</param>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments("missing.p12")]
    [Arguments("")]
    public async Task AMissingCertificateIsNamed(string path, CancellationToken token)
    {
        var read = await Assert.That(() => DocumentOpening.ReadCertificate(path)).Throws<DocumentOpenException>();
        var opened = await Assert.That(async () => _ = await DocumentOpening.OpenWithCertificateAsync(new(), FilePath, path, string.Empty, token)).Throws<DocumentOpenException>();

        await Assert.That(read!.Error).IsEqualTo(DocumentOpenError.Certificate);
        await Assert.That(opened!.Message).IsEqualTo($"The certificate file '{path}' could not be read.");
    }
}
