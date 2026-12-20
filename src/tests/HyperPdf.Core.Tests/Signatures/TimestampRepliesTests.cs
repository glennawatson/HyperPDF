// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Security.Cryptography;
using HyperPdf.Core.Signatures.Signing;
using HyperPdf.Http.Signatures;
using HyperPdfLibrary.Signatures;
using HyperPdfLibrary.Signing;
using ReactiveUI.Primitives;

namespace HyperPdf.Core.Tests.Signatures;

/// <summary>Tests what is made of a timestamp authority's answer.</summary>
public sealed class TimestampRepliesTests
{
    /// <summary>The bytes of a SHA-256 hash.</summary>
    private const int HashLength = 32;

    /// <summary>Each signing digest asks the authority for the same digest.</summary>
    /// <param name="signing">The signing digest.</param>
    /// <param name="asked">The digest asked for.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(SigningDigest.Sha256, PdfDigestMethod.Sha256)]
    [Arguments(SigningDigest.Sha384, PdfDigestMethod.Sha384)]
    [Arguments(SigningDigest.Sha512, PdfDigestMethod.Sha512)]
    [Arguments(SigningDigest.Sha3_256, PdfDigestMethod.Sha3_256)]
    [Arguments(SigningDigest.Sha3_384, PdfDigestMethod.Sha3_384)]
    [Arguments(SigningDigest.Sha3_512, PdfDigestMethod.Sha3_512)]
    [Arguments(SigningDigest.Shake256, PdfDigestMethod.Shake256)]
    public async Task AsksForTheSigningDigest(SigningDigest signing, PdfDigestMethod asked) =>
        await Assert.That(TimestampReplies.ToPdfDigest(signing)).IsEqualTo(asked);

    /// <summary>A server that refuses is named by its status, and an answer that is not a timestamp is refused.</summary>
    /// <param name="status">The server's status.</param>
    /// <param name="words">Words the failure holds.</param>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(HttpStatusCode.ServiceUnavailable, "The timestamp server answered 503")]
    [Arguments(HttpStatusCode.OK, "")]
    public async Task RefusesAnAnswerThatIsNoTimestamp(HttpStatusCode status, string words, CancellationToken token)
    {
        using var response = new HttpResponseMessage(status) { Content = new ByteArrayContent([1]) };
        var request = PdfTimestampRequest.Create(new byte[HashLength], PdfDigestMethod.Sha256);

        var error = await Assert.That(() => TimestampReplies.ReadToken(response, request).ToTask(token)).Throws<CryptographicException>();

        await Assert.That(error!.Message).Contains(words);
    }
}
