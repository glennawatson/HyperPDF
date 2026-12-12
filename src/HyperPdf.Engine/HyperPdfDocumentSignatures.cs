// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Security.Cryptography.X509Certificates;
using HyperPdf.Core.Signatures;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.Signatures;

namespace HyperPdf.Engine;

/// <summary>Implements DocumentSignatures over the document's owned state.</summary>
internal static class HyperPdfDocumentSignatures
{
    /// <summary>Gets SignatureCount.</summary>
    /// <param name="self">The owning document.</param>
    /// <returns>The current value.</returns>
    internal static int GetSignatureCount(HyperPdfDocument self) => self.IsDisposed ? 0 : PdfDocumentAttachments.GetSignatures(self.Document).Count;

    /// <summary>Reads every digital signature.</summary>
    /// <param name="self">The owning document.</param>
    /// <returns>The signatures as stored.</returns>
    internal static RawSignature[] GetSignatures(HyperPdfDocument self)
    {
        if (self.IsDisposed)
        {
            return [];
        }

        if (Volatile.Read(ref self.Signatures) is { } cached)
        {
            return cached;
        }

        var source = PdfDocumentAttachments.GetSignatures(self.Document);
        var signatures = new RawSignature[source.Count];
        for (var i = 0; i < signatures.Length; i++)
        {
            var field = source[i];
            signatures[i] = new(field.Index, field.Contents, field.ByteRange, field.SubFilter, field.Reason, field.SigningTime);
        }

        Volatile.Write(ref self.Signatures, signatures);
        return signatures;
    }

    /// <summary>Checks each signed revision with the library and adapts the results for the viewer.</summary>
    /// <param name="self">The owning document.</param>
    /// <param name="cancellationToken">Cancels the check.</param>
    /// <returns>The signed fields and their verification results.</returns>
    internal static DocumentSignature[] Validate(HyperPdfDocument self, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var access = HyperPdfNavigation.EnterPageRead(self);
        if (self.IsDisposed)
        {
            return [];
        }

        var document = self.Document;
        var reports = PdfDocumentSignatureValidation.ValidateSignatures(document);
        cancellationToken.ThrowIfCancellationRequested();
        var hasLtv = PdfDocumentSignatureValidation.GetSecurityStore(document).HasRevocationData;
        var signatures = new List<DocumentSignature>(reports.Count);
        foreach (var report in reports)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (report.Signature.IsSigned)
            {
                signatures.Add(ToSignature(report, hasLtv));
            }
        }

        return [..signatures];
    }

    /// <summary>Maps one library report to the status and certificate details the reader shows.</summary>
    /// <param name="report">The verification report.</param>
    /// <param name="hasLtv">Whether the document stores revocation data.</param>
    /// <returns>The signature shown by the viewer.</returns>
    private static DocumentSignature ToSignature(PdfSignatureValidationReport report, bool hasLtv)
    {
        var field = report.Signature.Field;
        var cms = report.Cms;
        var signer = cms.Signer;
        var timestamp = ToTimestamp(cms.Timestamp);
        return new(
            field.Index,
            signer?.GetNameInfo(X509NameType.SimpleName, false) ?? report.Signature.SignerName,
            signer?.GetNameInfo(X509NameType.SimpleName, true) ?? string.Empty,
            cms.SigningTime ?? field.SigningTime,
            field.Reason,
            Integrity(report),
            cms.Chain?.IsTrusted == true,
            cms.Detail)
        {
            Timestamp = timestamp,
            IsDocumentTimestamp = report.Signature.IsDocumentTimestamp,
            HasLongTermValidation = hasLtv,
            CheckedAt = timestamp is { IsValid: true } ? timestamp.Time : null,
        };
    }

    /// <summary>Maps the timestamp and its authority's trust result.</summary>
    /// <param name="timestamp">The timestamp from the library.</param>
    /// <returns>The timestamp shown by the reader, or null when there is none.</returns>
    private static SignatureTimestamp? ToTimestamp(PdfTimestampResult? timestamp) =>
        timestamp is null
            ? null
            : new(timestamp.Time, timestamp.Authority?.GetNameInfo(X509NameType.SimpleName, false) ?? string.Empty, timestamp.IsValid, timestamp.IsValid && timestamp.Chain?.IsTrusted == true)
            {
                IsSupported = timestamp.Status != PdfCmsStatus.Unsupported,
            };

    /// <summary>Preserves the distinction between a signature that failed and one that could not be checked.</summary>
    /// <param name="report">The library's verification report.</param>
    /// <returns>The integrity state shown by the reader.</returns>
    private static SignatureIntegrity Integrity(PdfSignatureValidationReport report) => report.Cms.Status switch
    {
        PdfCmsStatus.Checked when report.DigestValid && report.SignatureValid =>
            report.ModifiedAfterSigning ? SignatureIntegrity.ChangedAfterSigning : SignatureIntegrity.Intact,
        PdfCmsStatus.Unsupported => SignatureIntegrity.Unsupported,
        PdfCmsStatus.DigestNotAllowed => SignatureIntegrity.DigestNotAllowed,
        PdfCmsStatus.CurveDigestNotAllowed => SignatureIntegrity.CurveDigestNotAllowed,
        PdfCmsStatus.UnnamedCurve => SignatureIntegrity.UnnamedCurve,
        PdfCmsStatus.DigestMismatch => SignatureIntegrity.DigestMismatch,
        _ => SignatureIntegrity.Invalid,
    };
}
