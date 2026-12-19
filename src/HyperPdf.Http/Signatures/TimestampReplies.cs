// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using HyperPdf.Core.Signatures.Signing;
using HyperPdfLibrary.Signatures;
using HyperPdfLibrary.Signing;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Http.Signatures;

/// <summary>Reads what a timestamp authority answers.</summary>
internal static class TimestampReplies
{
    /// <summary>How long the authority may take to answer.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    /// <summary>Reads the reply of the authority and checks it matches the request.</summary>
    /// <param name="response">The authority's response.</param>
    /// <param name="request">The request that was sent.</param>
    /// <returns>A cold signal giving the DER-encoded token once.</returns>
    internal static IObservable<byte[]> ReadToken(HttpResponseMessage response, PdfTimestampRequest request)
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
    internal static ITimestampAuthorityApi CreateApi(string authority) =>
        RefitClients.CreateTimestampAuthorityApi(new() { BaseAddress = new(authority), Timeout = Timeout });

    /// <summary>Maps the signing digest to the timestamp request's digest.</summary>
    /// <param name="digest">The digest.</param>
    /// <returns>The library digest.</returns>
    internal static PdfDigestMethod ToPdfDigest(SigningDigest digest) => digest switch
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
