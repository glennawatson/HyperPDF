// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Formats.Asn1;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Advanced;
using ReactiveUI.Primitives.Signals;
using Refit;

namespace HyperPdf.Http.Signatures;

/// <summary>Builds the questions asked about a certificate and reads the answers.</summary>
internal static class RevocationRequests
{
    /// <summary>The most bytes read from one reply.</summary>
    private const int MaxReplyBytes = 4_194_304;

    /// <summary>The bytes read from a reply at a time.</summary>
    private const int ChunkBytes = 16_384;

    /// <summary>The object identifier of the SHA-256 digest used for certificate identifiers in RFC 9919.</summary>
    private const string Sha256Oid = "2.16.840.1.101.3.4.2.1";

    /// <summary>The object identifier of the CRL distribution points extension.</summary>
    private const string CrlDistributionPointsOid = "2.5.29.31";

    /// <summary>The ASN.1 tag number of a uniformResourceIdentifier general name.</summary>
    private const int UriTag = 6;

    /// <summary>The ASN.1 tag number of the distributionPoint field of a distribution point.</summary>
    private const int DistributionPointTag = 0;

    /// <summary>The ASN.1 tag number of the fullName choice of a distribution point name.</summary>
    private const int FullNameTag = 0;

    /// <summary>The value of the responseStatus <c>successful</c> in an OCSP response.</summary>
    private const int OcspSuccessful = 0;

    /// <summary>Builds the DER OCSP request for one certificate (RFC 6960, 4.1.1).</summary>
    /// <param name="subject">The certificate.</param>
    /// <param name="issuer">The certificate's issuer.</param>
    /// <returns>The request.</returns>
    internal static byte[] BuildOcspRequest(X509Certificate2 subject, X509Certificate2 issuer)
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSequence())
        {
            using (writer.PushSequence())
            {
                using (writer.PushSequence())
                {
                    using (writer.PushSequence())
                    {
                        using (writer.PushSequence())
                        {
                            using (writer.PushSequence())
                            {
                                writer.WriteObjectIdentifier(Sha256Oid);
                            }

                            // RFC 9919 requires SHA-256 for the issuer name and public-key hashes.
                            writer.WriteOctetString(SHA256.HashData(subject.IssuerName.RawData));
                            writer.WriteOctetString(SHA256.HashData(issuer.PublicKey.EncodedKeyValue.RawData));
                            writer.WriteIntegerUnsigned(Convert.FromHexString(subject.SerialNumber));
                        }
                    }
                }
            }
        }

        return writer.Encode();
    }

    /// <summary>Lists the OCSP responder addresses a certificate names.</summary>
    /// <param name="certificate">The certificate.</param>
    /// <returns>The addresses.</returns>
    internal static List<Uri> OcspAddresses(X509Certificate2 certificate)
    {
        var addresses = new List<Uri>();
        foreach (var extension in certificate.Extensions)
        {
            if (extension is X509AuthorityInformationAccessExtension access)
            {
                AddWeb(addresses, access.EnumerateOcspUris());
            }
        }

        return addresses;
    }

    /// <summary>Lists the issuer certificate addresses a certificate names.</summary>
    /// <param name="certificate">The certificate.</param>
    /// <returns>The addresses.</returns>
    internal static List<Uri> IssuerAddresses(X509Certificate2 certificate)
    {
        var addresses = new List<Uri>();
        foreach (var extension in certificate.Extensions)
        {
            if (extension is X509AuthorityInformationAccessExtension access)
            {
                AddWeb(addresses, access.EnumerateCAIssuersUris());
            }
        }

        return addresses;
    }

    /// <summary>Lists the CRL addresses a certificate names in its distribution points.</summary>
    /// <param name="certificate">The certificate.</param>
    /// <returns>The addresses.</returns>
    internal static List<Uri> CrlAddresses(X509Certificate2 certificate)
    {
        var addresses = new List<Uri>();
        foreach (var extension in certificate.Extensions)
        {
            if (extension.Oid?.Value == CrlDistributionPointsOid)
            {
                ReadDistributionPoints(extension.RawData, addresses);
            }
        }

        return addresses;
    }

    /// <summary>Determines whether an OCSP response reports success (RFC 6960, 4.2.1).</summary>
    /// <param name="response">The DER response.</param>
    /// <returns><see langword="true"/> when the response status is successful.</returns>
    internal static bool IsSuccessful(byte[] response)
    {
        try
        {
            var reader = new AsnReader(response, AsnEncodingRules.DER).ReadSequence();
            var status = reader.ReadEnumeratedBytes();
            return status.Length == 1 && status.Span[0] == OcspSuccessful;
        }
        catch (AsnContentException)
        {
            return false;
        }
    }

    /// <summary>Determines whether some bytes are a DER certificate.</summary>
    /// <param name="data">The bytes.</param>
    /// <returns><see langword="true"/> when they load as a certificate.</returns>
    internal static bool IsCertificate(byte[] data)
    {
        try
        {
            using var certificate = X509CertificateLoader.LoadCertificate(data);
            return true;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    /// <summary>Asks the addresses one at a time, only asking the next when the one before gave nothing usable.</summary>
    /// <param name="addresses">The addresses, best first.</param>
    /// <param name="send">Asks one address.</param>
    /// <param name="isUsable">Tells whether a reply is what was wanted.</param>
    /// <returns>A cold signal giving the first usable reply, or <see langword="null"/> when no address gave one, once.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservable<byte[]?> FirstUsable(List<Uri> addresses, Func<Uri, IObservable<byte[]?>> send, Func<byte[], bool> isUsable) =>
        new MaxConcurrentEnumerableBlendSignal<byte[]?>(Requests(addresses, send), 1)
            .Where(reply => reply is not null && isUsable(reply))
            .Take(1)
            .DefaultIfEmpty(null);

    /// <summary>Tells whether a failure only means the responder gave no data: it was unreachable, answered badly or timed out.</summary>
    /// <param name="exception">The failure.</param>
    /// <returns><see langword="true"/> when the failure is a gap in the data and not a fault in this program.</returns>
    internal static bool IsGap(Exception exception) =>
        exception is HttpRequestException or ApiException or ApiRequestException or TaskCanceledException or TimeoutException;

    /// <summary>Reads the body of a response, giving no data for a refusal or a reply that is too big.</summary>
    /// <param name="response">The response.</param>
    /// <returns>A cold signal giving the body, or <see langword="null"/> when there is none to use, once.</returns>
    internal static IObservable<byte[]?> ReadReply(HttpResponseMessage response) =>
        response.IsSuccessStatusCode ? Signal.FromAsync(token => ReadLimitedAsync(response, token)) : Signal.Return<byte[]?>(null);

    /// <summary>Reads the web addresses out of a CRL distribution points extension.</summary>
    /// <param name="data">The extension's DER value.</param>
    /// <param name="addresses">Receives the addresses.</param>
    private static void ReadDistributionPoints(byte[] data, List<Uri> addresses)
    {
        try
        {
            var points = new AsnReader(data, AsnEncodingRules.DER).ReadSequence();
            while (points.HasData)
            {
                var point = points.ReadSequence();
                if (!point.HasData || !point.PeekTag().HasSameClassAndValue(new(TagClass.ContextSpecific, DistributionPointTag)))
                {
                    continue;
                }

                var name = point.ReadSequence(new(TagClass.ContextSpecific, DistributionPointTag));
                if (name.HasData && name.PeekTag().HasSameClassAndValue(new(TagClass.ContextSpecific, FullNameTag)))
                {
                    AddNames(name.ReadSequence(new(TagClass.ContextSpecific, FullNameTag)), addresses);
                }
            }
        }
        catch (AsnContentException)
        {
            // A damaged extension names no addresses; the certificate's other sources are still tried.
        }
    }

    /// <summary>Adds the web addresses among some general names.</summary>
    /// <param name="names">The general names.</param>
    /// <param name="addresses">Receives the addresses.</param>
    private static void AddNames(AsnReader names, List<Uri> addresses)
    {
        while (names.HasData)
        {
            if (names.PeekTag().HasSameClassAndValue(new(TagClass.ContextSpecific, UriTag)))
            {
                var text = names.ReadCharacterString(UniversalTagNumber.IA5String, new(TagClass.ContextSpecific, UriTag));
                AddWeb(addresses, [text]);
            }
            else
            {
                _ = names.ReadEncodedValue();
            }
        }
    }

    /// <summary>Adds the addresses that are absolute web addresses.</summary>
    /// <param name="addresses">Receives the addresses.</param>
    /// <param name="candidates">The texts to try.</param>
    private static void AddWeb(List<Uri> addresses, IEnumerable<string> candidates)
    {
        foreach (var text in candidates)
        {
            if (Uri.TryCreate(text, UriKind.Absolute, out var address) && (address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps))
            {
                addresses.Add(address);
            }
        }
    }

    /// <summary>Makes the request for each address only when the one before has been used up.</summary>
    /// <param name="addresses">The addresses, best first.</param>
    /// <param name="send">Asks one address.</param>
    /// <returns>The requests, made one at a time as they are asked for.</returns>
    private static IEnumerable<IObservable<byte[]?>> Requests(List<Uri> addresses, Func<Uri, IObservable<byte[]?>> send)
    {
        foreach (var address in addresses)
        {
            yield return send(address);
        }
    }

    /// <summary>Reads a reply up to the size limit.</summary>
    /// <param name="response">The response.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The body, or <see langword="null"/> when the reply is too big.</returns>
    private static async Task<byte[]?> ReadLimitedAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.Content.Headers.ContentLength > MaxReplyBytes)
        {
            return null;
        }

        var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using (stream.ConfigureAwait(false))
        {
            await using var body = new MemoryStream();
            var buffer = new byte[ChunkBytes];
            int read;
            while ((read = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
            {
                if (body.Length + read > MaxReplyBytes)
                {
                    return null;
                }

                body.Write(buffer, 0, read);
            }

            return body.ToArray();
        }
    }
}
