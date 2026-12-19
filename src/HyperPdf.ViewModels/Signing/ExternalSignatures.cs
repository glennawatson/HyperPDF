// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using HyperPdf.Core.Signatures.Signing;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Signing;

/// <summary>Words a signature that waits for another program, and saves what that program needs.</summary>
internal static class ExternalSignatures
{
    /// <summary>Determines whether an exception is a signing failure to tell the user about, rather than a bug.</summary>
    /// <param name="exception">The exception.</param>
    /// <returns><see langword="true"/> for a damaged file, a refusal, an answer that does not fit, a file error or an unreachable timestamp server.</returns>
    internal static bool IsSigningFailure(Exception exception) =>
        exception is InvalidDataException or SigningRefusedException or ArgumentException or NotSupportedException or CryptographicException
            or IOException or UnauthorizedAccessException or HttpRequestException or InvalidOperationException;

    /// <summary>Writes the bytes the signer must sign.</summary>
    /// <param name="path">Where to save them.</param>
    /// <param name="bytes">The bytes.</param>
    /// <returns>The completion value.</returns>
    internal static RxVoid WriteFile(string path, ReadOnlyMemory<byte> bytes)
    {
        File.WriteAllBytes(path, bytes.Span);
        return RxVoid.Default;
    }

    /// <summary>Describes a prepared signature in plain words, with the digest a hash-based signer needs.</summary>
    /// <param name="pending">The prepared signature.</param>
    /// <returns>The description, one point per line.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static string DescribePending(IPendingSignature pending) => OptimizeReportText.Join(
        [UiText.Format("Signature field: {0}.", pending.FieldName), UiText.Format(
                "Signature type: {0}, digest {1}.",
                SigningPreviewText
                .FormatName(pending.Format),
                SigningPreviewText.DigestName(pending.Digest)), UiText
            .Format(
                "Bytes to sign: {0} bytes (DER signed attributes). Your signer hashes them and signs the hash.",
                pending
                .SignedAttributes.Length.ToString(CultureInfo.CurrentCulture)), UiText.Format(
            "Document digest, if your signing service wants a hash: {0}",
            Convert.ToHexString(pending.DocumentDigest.Span))]);
}
