// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdf.Core.Signatures;
using HyperPdf.TestAssets;

namespace HyperPdf.Engine.Tests;

/// <summary>Checks the signature information shown by the viewer.</summary>
public sealed class SignatureSourceTests
{
    /// <summary>A signed document shows its signer and separates content integrity from certificate trust.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ValidateSignatures_SelfSignedDocument_ReportsIntactAndUntrusted(CancellationToken cancellationToken)
    {
        using var certificate = TestSignedPdf.CreateCertificate(TimeProvider.System);
        using var test = new HyperPdfTestDocument(TestSignedPdf.Create(1, certificate));
        var source = DocumentFeature<ISignatureSource>.Cast(test.Document)!;

        var result = source.ValidateSignatures(cancellationToken).Single();

        await Assert.That(result.SignerName).IsEqualTo(TestSignedPdf.SignerName);
        await Assert.That(result.Reason).IsEqualTo(TestSignedPdf.Reason);
        await Assert.That(result.Integrity).IsEqualTo(SignatureIntegrity.Intact);
        await Assert.That(result.IsTrusted).IsFalse();
    }
}
