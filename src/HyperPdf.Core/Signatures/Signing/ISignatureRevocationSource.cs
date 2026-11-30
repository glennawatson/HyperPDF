// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Core.Signatures.Signing;

/// <summary>Finds the revocation data and missing issuer certificates that long-term validation data needs.</summary>
public interface ISignatureRevocationSource
{
    /// <summary>Gets an OCSP response (RFC 6960) saying whether a certificate was revoked.</summary>
    /// <param name="certificate">The DER certificate.</param>
    /// <param name="issuer">The DER certificate of its issuer.</param>
    /// <returns>A cold signal giving the DER response, or <see langword="null"/> when none can be had, once; unsubscribing cancels the lookup.</returns>
    IObservable<byte[]?> GetOcspResponse(byte[] certificate, byte[] issuer);

    /// <summary>Gets a certificate revocation list (RFC 5280) that covers a certificate.</summary>
    /// <param name="certificate">The DER certificate.</param>
    /// <returns>A cold signal giving the DER list, or <see langword="null"/> when none can be had, once; unsubscribing cancels the lookup.</returns>
    IObservable<byte[]?> GetCrl(byte[] certificate);

    /// <summary>Gets the issuer of a certificate when the chain is missing it.</summary>
    /// <param name="certificate">The DER certificate.</param>
    /// <returns>A cold signal giving the DER issuer certificate, or <see langword="null"/> when none can be had, once; unsubscribing cancels the lookup.</returns>
    IObservable<byte[]?> GetIssuer(byte[] certificate);
}
