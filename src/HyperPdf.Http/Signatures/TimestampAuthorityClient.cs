// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using HyperPdf.Core.Signatures.Signing;
using HyperPdfLibrary.Signatures;
using HyperPdfLibrary.Signing;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Http.Signatures;

/// <summary>
/// Gets timestamp tokens from an RFC 3161 timestamp authority over HTTP, such as a certificate authority's free
/// service, so signatures carry a trusted signing time. Only a hash of what is stamped is sent, never the document.
/// </summary>
[DebuggerDisplay("TimestampAuthorityClient: {_address}")]
public sealed class TimestampAuthorityClient : ISignatureTimestamper
{
    /// <summary>The usual size of a token with the authority's certificate chain, in bytes.</summary>
    private const int UsualTokenSize = 6_000;

    /// <summary>How long the authority may take to answer.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    /// <summary>The clients shared by every instance, one for each authority.</summary>
    private static readonly ConcurrentDictionary<string, Lazy<ITimestampAuthorityApi>> Clients = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The authority's address.</summary>
    private readonly Uri _address;

    /// <summary>The Refit client.</summary>
    private readonly ITimestampAuthorityApi _api;

    /// <summary>Initializes a new instance of the <see cref="TimestampAuthorityClient"/> class.</summary>
    /// <param name="address">The authority's address, for example <c>http://timestamp.digicert.com</c>.</param>
    public TimestampAuthorityClient(Uri address)
    {
        ArgumentNullException.ThrowIfNull(address);
        _address = address;

        // One HTTP client serves every request to an authority for the life of the process, as HttpClient is meant to be
        // used, so a client made for each signing does not leave a connection pool nothing disposes.
        _api = Clients.GetOrAdd(address.GetLeftPart(UriPartial.Authority), static authority => new(() => CreateApi(authority))).Value;
    }

    /// <inheritdoc/>
    public int EstimatedTokenSize => UsualTokenSize;

    /// <summary>Asks the authority for a token over a hash and checks the reply matches the request.</summary>
    /// <param name="hash">The hash to stamp.</param>
    /// <param name="digest">The digest that made the hash.</param>
    /// <returns>
    /// A cold signal giving the DER-encoded token once; unsubscribing stops waiting for the authority. It fails with
    /// <see cref="CryptographicException"/> when the authority refused the request or answered with something other than a matching token.
    /// </returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> Timestamp(ReadOnlyMemory<byte> hash, SigningDigest digest) =>
        Signal.Defer(() =>
        {
            var request = PdfTimestampRequest.Create(hash, ToPdfDigest(digest));
            return Signal.Using(
                () => new ByteArrayContent(request.Encode()),
                content =>
                {
                    content.Headers.ContentType = new(PdfTimestampRequest.RequestMediaType);
                    return _api.Stamp(_address.PathAndQuery.TrimStart('/'), content)
                        .SwitchMap(response => Signal.Using(() => response, reply => ReadToken(reply, request)));
                });
        });

    /// <summary>Reads the reply of the authority and checks it matches the request.</summary>
    /// <param name="response">The authority's response.</param>
    /// <param name="request">The request that was sent.</param>
    /// <returns>A cold signal giving the DER-encoded token once.</returns>
    private static IObservable<byte[]> ReadToken(HttpResponseMessage response, PdfTimestampRequest request)
    {
        // Reading the body of an HTTP response is the framework's own async API.
        return response.IsSuccessStatusCode
            ? Signal.FromAsync(token => response.Content.ReadAsByteArrayAsync(token)).Select(reply => request.ReadResponse(reply))
            : Signal.Throw<byte[]>(new CryptographicException($"The timestamp server answered {(int)response.StatusCode} {response.ReasonPhrase}."));
    }

    /// <summary>Makes the client of an authority.</summary>
    /// <param name="authority">The scheme and host.</param>
    /// <returns>The client.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ITimestampAuthorityApi CreateApi(string authority) =>
        RefitClients.CreateTimestampAuthorityApi(new() { BaseAddress = new(authority), Timeout = Timeout });

    /// <summary>Maps the signing digest to the timestamp request's digest.</summary>
    /// <param name="digest">The digest.</param>
    /// <returns>The library digest.</returns>
    private static PdfDigestMethod ToPdfDigest(SigningDigest digest) => digest switch
    {
        SigningDigest.Sha384 => PdfDigestMethod.Sha384,
        SigningDigest.Sha512 => PdfDigestMethod.Sha512,
        SigningDigest.Sha3_256 => PdfDigestMethod.Sha3_256,
        SigningDigest.Sha3_384 => PdfDigestMethod.Sha3_384,
        SigningDigest.Sha3_512 => PdfDigestMethod.Sha3_512,
        SigningDigest.Shake256 => PdfDigestMethod.Shake256,
        _ => PdfDigestMethod.Sha256,
    };
}
