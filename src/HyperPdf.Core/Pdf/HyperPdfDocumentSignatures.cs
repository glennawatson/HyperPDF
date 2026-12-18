// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Formats.Asn1;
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
        if (self.IsDisposed)
        {
            return [];
        }

        var document = self.Document;
        var reports = PdfDocumentSignatureValidation.ValidateSignatures(document);
        cancellationToken.ThrowIfCancellationRequested();
        var store = PdfDocumentSignatureValidation.GetSecurityStore(document);
        var padesReports = PdfPadesReader.Read(document);
        var padesIndex = 0;
        var signatures = new List<DocumentSignature>(reports.Count);
        foreach (var report in reports)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!report.Signature.IsSigned)
            {
                continue;
            }

            var pades = SignaturePadesLevel.None;
            if (!report.Signature.IsDocumentTimestamp && padesIndex < padesReports.Length)
            {
                pades = ToPadesLevel(padesReports[padesIndex].Level);
                padesIndex++;
            }

            signatures.Add(ToSignature(report, store, pades));
        }

        return [..signatures];
    }

    /// <summary>Maps one library report to the status and certificate details the reader shows.</summary>
    /// <param name="report">The verification report.</param>
    /// <param name="store">The document security store.</param>
    /// <param name="padesLevel">The classified PAdES baseline level.</param>
    /// <returns>The signature shown by the viewer.</returns>
    private static DocumentSignature ToSignature(PdfSignatureValidationReport report, PdfSecurityStore store, SignaturePadesLevel padesLevel)
    {
        var field = report.Signature.Field;
        var cms = report.Cms;
        var signer = cms.Signer;
        var timestamp = ToTimestamp(cms.Timestamp);
        var vri = FindVri(store, field.Contents);
        return new(
            field.Index,
            SignerNameOf(signer, report.Signature.SignerName),
            IssuerNameOf(signer),
            cms.SigningTime ?? field.SigningTime,
            field.Reason,
            Integrity(report),
            cms.Chain?.IsTrusted == true,
            cms.Detail)
        {
            Timestamp = timestamp,
            IsDocumentTimestamp = report.Signature.IsDocumentTimestamp,
            HasLongTermValidation = HasRevocation(store, vri),
            CheckedAt = CheckedTimeOf(timestamp, vri),
            Location = report.Signature.Location,
            ContactInfo = report.Signature.ContactInfo,
            IsCertification = report.Signature.IsCertification,
            CoversWholeDocument = report.CoversWholeDocument,
            PadesLevel = padesLevel,
        };
    }

    /// <summary>Gets the signer's display name from the certificate or signature dictionary.</summary>
    /// <param name="signer">The signer certificate, if any.</param>
    /// <param name="fallback">The dictionary signer name.</param>
    /// <returns>The display name.</returns>
    private static string SignerNameOf(X509Certificate2? signer, string fallback) =>
        signer?.GetNameInfo(X509NameType.SimpleName, false) ?? fallback;

    /// <summary>Gets the certificate issuer's display name.</summary>
    /// <param name="signer">The signer certificate, if any.</param>
    /// <returns>The issuer name, or empty.</returns>
    private static string IssuerNameOf(X509Certificate2? signer) =>
        signer?.GetNameInfo(X509NameType.SimpleName, true) ?? string.Empty;

    /// <summary>Determines whether the document store or signature VRI record carries revocation data.</summary>
    /// <param name="store">The document security store.</param>
    /// <param name="vri">The signature's VRI record, if any.</param>
    /// <returns><see langword="true"/> when revocation data is stored.</returns>
    private static bool HasRevocation(PdfSecurityStore store, PdfValidationRelatedInfo? vri) =>
        store.HasRevocationData || (vri is not null && vri.OcspResponses.Length + vri.Crls.Length > 0);

    /// <summary>Determines the effective validation timestamp for the signature.</summary>
    /// <param name="timestamp">The signature or document timestamp, if any.</param>
    /// <param name="vri">The signature's VRI record, if any.</param>
    /// <returns>The validation time, or <see langword="null"/>.</returns>
    private static DateTimeOffset? CheckedTimeOf(SignatureTimestamp? timestamp, PdfValidationRelatedInfo? vri) =>
        timestamp is { IsValid: true } ? timestamp.Time : vri?.CreatedAt;

    /// <summary>Looks up a signature's per-signature validation record in the security store.</summary>
    /// <param name="store">The security store.</param>
    /// <param name="contents">The signature's /Contents bytes.</param>
    /// <returns>The validation record, or <see langword="null"/>.</returns>
    private static PdfValidationRelatedInfo? FindVri(PdfSecurityStore store, byte[] contents)
    {
        if (store.Vri.Count == 0 || contents.Length == 0)
        {
            return null;
        }

        var encodedLength = AsnDecoder.TryReadEncodedValue(contents, AsnEncodingRules.BER, out _, out _, out _, out var consumed)
            ? consumed
            : TrimZeroPadding(contents);
        return store.FindVri(contents, encodedLength);
    }

    /// <summary>Finds the length of signature contents without trailing zero padding.</summary>
    /// <param name="contents">The padded contents.</param>
    /// <returns>The trimmed byte length.</returns>
    private static int TrimZeroPadding(ReadOnlySpan<byte> contents)
    {
        var end = contents.Length;
        while (end > 0 && contents[end - 1] == 0)
        {
            end--;
        }

        return end;
    }

    /// <summary>Maps the library's PAdES baseline level to the app's enum.</summary>
    /// <param name="level">The library's PAdES level.</param>
    /// <returns>The app's PAdES level.</returns>
    private static SignaturePadesLevel ToPadesLevel(PdfPadesLevel level) => level switch
    {
        PdfPadesLevel.BaselineB => SignaturePadesLevel.BaselineB,
        PdfPadesLevel.BaselineT => SignaturePadesLevel.BaselineT,
        PdfPadesLevel.BaselineLt => SignaturePadesLevel.BaselineLt,
        PdfPadesLevel.BaselineLta => SignaturePadesLevel.BaselineLta,
        _ => SignaturePadesLevel.None,
    };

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
