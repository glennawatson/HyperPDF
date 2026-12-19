// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Core.Signatures;

/// <summary>A checked digital signature.</summary>
/// <param name="Index">The signature's index in the document.</param>
/// <param name="SignerName">The signer's name from the certificate, or an empty string when unknown.</param>
/// <param name="Issuer">Who issued the signer's certificate.</param>
/// <param name="SigningTime">When it was signed, if known.</param>
/// <param name="Reason">The reason the signer gave, or an empty string.</param>
/// <param name="Integrity">Whether the signed content is unchanged.</param>
/// <param name="IsTrusted">Whether the signer's certificate chains to a certificate this computer trusts.</param>
/// <param name="Detail">A short explanation when the signature could not be checked or is not trusted.</param>
[DebuggerDisplay("DocumentSignature: {SignerName}: {Integrity}, trusted {IsTrusted}")]
public sealed record DocumentSignature(int Index, string SignerName, string Issuer, DateTimeOffset? SigningTime, string Reason, SignatureIntegrity Integrity, bool IsTrusted, string Detail)
{
    /// <summary>Gets the trusted timestamp on the signature, or on the document for a document timestamp, if any.</summary>
    public SignatureTimestamp? Timestamp { get; init; }

    /// <summary>Gets a value indicating whether this is a document timestamp rather than a person's signature.</summary>
    public bool IsDocumentTimestamp { get; init; }

    /// <summary>Gets a value indicating whether the file stores the revocation data long-term validation needs (PAdES LTV).</summary>
    public bool HasLongTermValidation { get; init; }

    /// <summary>Gets the time the certificate was checked at: the trusted timestamp's time, or <see langword="null"/> when it was checked as of now.</summary>
    public DateTimeOffset? CheckedAt { get; init; }

    /// <summary>Gets the location recorded by the signer, or an empty string.</summary>
    public string Location { get; init; } = string.Empty;

    /// <summary>Gets the contact information recorded by the signer, or an empty string.</summary>
    public string ContactInfo { get; init; } = string.Empty;

    /// <summary>Gets a value indicating whether this signature is the document's certification signature (DocMDP).</summary>
    public bool IsCertification { get; init; }

    /// <summary>Gets a value indicating whether the signature's byte range covers the entire file.</summary>
    public bool CoversWholeDocument { get; init; }

    /// <summary>Gets the PAdES baseline signature level reached by the stored signature evidence.</summary>
    public SignaturePadesLevel PadesLevel { get; init; }

    /// <summary>Gets who signed, or who stamped the document.</summary>
    public string Heading
    {
        get
        {
            var who = SignerName.Length > 0 ? SignerName : UiText.Get("Unknown signer");
            return IsDocumentTimestamp ? UiText.Format("Document timestamp by {0}", who) : who;
        }
    }

    /// <summary>Gets when and why it was signed, who issued the certificate, its timestamp and what the check found, each on a line of its own.</summary>
    public string Facts
    {
        get
        {
            var lines = new List<string>();
            if (SigningTime is { } time)
            {
                lines.Add(UiText.Format("Signed {0:f}", time.ToLocalTime()));
            }

            AddFact(lines, Reason.Length > 0 ? UiText.Format("Reason: {0}", Reason) : string.Empty);
            AddFact(lines, Issuer.Length > 0 ? UiText.Format("Certificate issued by {0}", Issuer) : string.Empty);
            AddFact(lines, TimestampSummary);
            AddFact(lines, PadesSummary);
            AddFact(lines, Detail);
            return string.Join('\n', lines);
        }
    }

    /// <summary>Gets a short label for the signature's PAdES baseline level, or an empty string when none is reached.</summary>
    public string PadesSummary => PadesLevel switch
    {
        SignaturePadesLevel.BaselineB => UiText.Get("PAdES B-B"),
        SignaturePadesLevel.BaselineT => UiText.Get("PAdES B-T"),
        SignaturePadesLevel.BaselineLt => UiText.Get("PAdES B-LT"),
        SignaturePadesLevel.BaselineLta => UiText.Get("PAdES B-LTA"),
        _ => string.Empty,
    };

    /// <summary>Gets a line about the timestamp and long-term validation, or an empty string when there is neither.</summary>
    public string TimestampSummary
    {
        get
        {
            var ltv = HasLongTermValidation ? UiText.Get(" Long-term validation data is stored in the file.") : string.Empty;
            return Timestamp switch
            {
                null => ltv.TrimStart(),
                { IsSupported: false } => UiText.Format("The timestamp from {0} uses a method this computer cannot check.{1}", Timestamp.Authority, ltv),
                { IsValid: false } => UiText.Format("The timestamp from {0} does not match.{1}", Timestamp.Authority, ltv),
                { IsTrusted: false } => UiText.Format("Timestamped {0:g} by {1}, whose certificate is not trusted on this computer.{2}", Timestamp.Time, Timestamp.Authority, ltv),
                _ => UiText.Format("Timestamped {0:g} by {1}; the certificate was checked as of that time.{2}", Timestamp.Time, Timestamp.Authority, ltv),
            };
        }
    }

    /// <summary>Gets a one-line summary in plain words.</summary>
    public string Summary => Integrity switch
    {
        SignatureIntegrity.Intact when IsDocumentTimestamp && IsTrusted => UiText.Get("Valid document timestamp; the document has not changed since it was stamped."),
        SignatureIntegrity.ChangedAfterSigning when IsDocumentTimestamp => UiText.Get("The stamped part is unchanged; the document was changed after it was stamped."),
        SignatureIntegrity.Intact when IsTrusted => UiText.Get("Valid signature; the document has not changed since it was signed."),
        SignatureIntegrity.Intact => UiText.Get("The document has not changed since it was signed, but the signer's certificate is not trusted on this computer."),
        SignatureIntegrity.ChangedAfterSigning => UiText.Get("The signed part is unchanged; the document was changed after signing."),
        SignatureIntegrity.Invalid => UiText.Get("The signature does not match: the signed content was altered or the signature is damaged."),
        SignatureIntegrity.Unsupported => UiText.Get("This signature could not be checked on this computer: it uses a method this computer cannot check. It is not known to be valid or invalid."),
        SignatureIntegrity.DigestNotAllowed => UiText.Get("The signature is not valid: it uses a method PDF does not allow."),
        SignatureIntegrity.CurveDigestNotAllowed => UiText.Get("The signature is not valid: it pairs an elliptic curve with a digest PDF does not allow."),
        SignatureIntegrity.UnnamedCurve => UiText.Get("The signature is not valid: the signer's certificate does not name its elliptic curve, which PDF requires."),
        SignatureIntegrity.DigestMismatch => UiText.Get("The signature is not valid: it hashes the signed attributes with a different digest from the content, which PDF does not allow."),
        _ => UiText.Get("This signature could not be checked."),
    };

    /// <summary>Adds a line when there is something to say.</summary>
    /// <param name="lines">The lines so far.</param>
    /// <param name="text">The line, or an empty string.</param>
    private static void AddFact(List<string> lines, string text)
    {
        if (text.Length > 0)
        {
            lines.Add(text);
        }
    }
}
