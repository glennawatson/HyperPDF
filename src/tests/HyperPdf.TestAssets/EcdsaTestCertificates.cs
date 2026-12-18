// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace HyperPdf.TestAssets;

/// <summary>Creates disposable ECDSA certificates for checking support for existing signed PDFs.</summary>
public static class EcdsaTestCertificates
{
    /// <summary>Creates a test issuer that can sign leaf certificates and OCSP responses.</summary>
    /// <param name="subject">The issuer's distinguished name.</param>
    /// <param name="from">The start of validity.</param>
    /// <param name="until">The end of validity.</param>
    /// <returns>The issuer with its private key.</returns>
    public static X509Certificate2 CreateIssuer(string subject, DateTimeOffset from, DateTimeOffset until)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest(subject, key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.DigitalSignature, true));
        return request.CreateSelfSigned(from, until);
    }

    /// <summary>Issues a test certificate whose key is only for signing.</summary>
    /// <param name="issuer">The issuer.</param>
    /// <param name="subject">The leaf's distinguished name.</param>
    /// <param name="from">The start of validity.</param>
    /// <param name="until">The end of validity.</param>
    /// <param name="serial">The certificate serial number.</param>
    /// <returns>The leaf certificate without its private key.</returns>
    public static X509Certificate2 Issue(X509Certificate2 issuer, string subject, DateTimeOffset from, DateTimeOffset until, ReadOnlySpan<byte> serial)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest(subject, key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        return request.Create(issuer, from, until, serial);
    }
}
