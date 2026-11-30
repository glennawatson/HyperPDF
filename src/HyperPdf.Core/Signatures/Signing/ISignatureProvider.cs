// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Core.Signatures.Signing;

/// <summary>Makes the signature value for a signature whose private key is outside the app, such as a hardware token or a remote signing service.</summary>
public interface ISignatureProvider
{
    /// <summary>Gets the signer's certificates and the kind of signature its key makes.</summary>
    SignerIdentity Identity { get; }

    /// <summary>Signs some bytes: the provider hashes them with the digest and signs the hash with the private key.</summary>
    /// <param name="data">The DER-encoded signed attributes (the bytes RFC 5652, 5.4 says to sign).</param>
    /// <param name="digest">The digest to hash with.</param>
    /// <returns>
    /// A cold signal giving the signature value once: PKCS #1 or PSS bytes for RSA, and the ASN.1 DER <c>Ecdsa-Sig-Value</c> for ECDSA.
    /// Unsubscribing cancels the signing, for example while a remote service answers.
    /// </returns>
    IObservable<byte[]> Sign(ReadOnlyMemory<byte> data, SigningDigest digest);
}
