// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using HyperPdf.Core.Signatures.Signing;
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
        _api = Clients.GetOrAdd(address.GetLeftPart(UriPartial.Authority), static authority => new(() => TimestampReplies.CreateApi(authority))).Value;
    }

    /// <inheritdoc/>
    public int EstimatedTokenSize => UsualTokenSize;

    /// <summary>Asks the authority for a token over a hash and checks the reply matches the request.</summary>
    /// <param name="hash">The hash to stamp.</param>
    /// <param name="digest">The digest that made the hash.</param>
    /// <returns>
    /// A cold signal giving the DER-encoded token once; unsubscribing stops waiting for the authority. It fails with
    /// <see cref="CryptographicException"/> when the authority refused the request or answered with something other than a matching token, and with
    /// <see cref="HttpRequestException"/> when it could not be reached.
    /// </returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> Timestamp(ReadOnlyMemory<byte> hash, SigningDigest digest) =>
        Signal.Defer(() =>
        {
            var request = PdfTimestampRequest.Create(hash, TimestampReplies.ToPdfDigest(digest));
            return Signal.Using(
                () => new ByteArrayContent(request.Encode()),
                content =>
                {
                    content.Headers.ContentType = new(PdfTimestampRequest.RequestMediaType);
                    return _api.Stamp(_address.PathAndQuery.TrimStart('/'), content)
                        .WithHttpFailures()
                        .SwitchMap(response => Signal.Using(() => response, reply => TimestampReplies.ReadToken(reply, request)));
                });
        });
}
