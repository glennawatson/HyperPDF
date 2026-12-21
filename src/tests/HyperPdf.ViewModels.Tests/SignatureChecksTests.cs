// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using HyperPdf.Core.Settings;
using HyperPdf.Core.Signatures;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Tests how checked signatures are summed up, and which failures are told to the reader.</summary>
public sealed class SignatureChecksTests
{
    /// <summary>The signer of the signature.</summary>
    private const string Signer = "Ada";

    /// <summary>One signature is named with its result, and several are counted.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task SignaturesAreSummedUp()
    {
        var trusted = Signature(Signer, SignatureIntegrity.Intact, true);
        var unknown = Signature(string.Empty, SignatureIntegrity.Intact, false);

        await Assert.That(SignatureChecks.BuildSummary([])).IsEmpty();
        await Assert.That(SignatureChecks.BuildSummary([trusted])).IsEqualTo($"{Signer}: {trusted.Summary}");
        await Assert.That(SignatureChecks.BuildSummary([unknown])).IsEqualTo(unknown.Summary);
        await Assert.That(SignatureChecks.BuildSummary([trusted, trusted])).IsEqualTo("All 2 signatures are valid and trusted.");
        await Assert.That(SignatureChecks.BuildSummary([trusted, unknown])).IsEqualTo("Checked 2 signatures (1 valid and trusted).");
    }

    /// <summary>A remembered certificate is found by its file.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task CertificateIsFoundByItsFile()
    {
        const string Second = "second.p12";
        List<RememberedCertificate> remembered = [new("first.p12", Signer, "1"), new(Second, Signer, "2")];

        await Assert.That(SignatureChecks.IndexOf(remembered, Second)).IsEqualTo(1);
        await Assert.That(SignatureChecks.IndexOf(remembered, "third.p12")).IsEqualTo(-1);
    }

    /// <summary>Problems with the file, certificate or network are told to the reader; a fault in the app is not hidden.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task OnlyExpectedFailuresAreToldToTheReader()
    {
        Exception[] expected =
        [
            new InvalidDataException(), new NotSupportedException(), new CryptographicException(), new IOException(), new UnauthorizedAccessException(),
            new HttpRequestException(), new TaskCanceledException(), new InvalidOperationException(),
        ];

        await Assert.That(Array.TrueForAll(expected, SignatureChecks.IsSigningFailure)).IsTrue();
        await Assert.That(SignatureChecks.IsSigningFailure(new ArgumentNullException(Signer))).IsFalse();
    }

    /// <summary>Checking gives the signatures, or passes on why they could not be checked.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task CheckingGivesTheSignaturesOrTheFailure(CancellationToken token)
    {
        var signature = Signature(Signer, SignatureIntegrity.Intact, true);
        var good = new CheckedSignatures([signature], null);
        var bad = new CheckedSignatures([], new CryptographicException("Damaged"));

        var checkedSignatures = await SignatureChecks.Verify(good).ToTask(token);

        await Assert.That(checkedSignatures.Single()).IsEqualTo(signature);
        await Assert.That(() => SignatureChecks.Verify(bad).ToTask(token)).Throws<CryptographicException>();
    }

    /// <summary>Unsubscribing stops a check that is still running.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task UnsubscribingStopsTheCheck(CancellationToken token)
    {
        var source = new EndlessCheck(new(TaskCreationOptions.RunContinuationsAsynchronously), new(TaskCreationOptions.RunContinuationsAsynchronously));

        var check = SignatureChecks.Verify(source).SubscribeSafe(static _ => { }, static _ => { });
        await source.Started.Task.WaitAsync(TimeSpan.FromMinutes(1), token);
        check.Dispose();

        await source.Stopped.Task.WaitAsync(TimeSpan.FromMinutes(1), token);
    }

    /// <summary>Makes a checked signature.</summary>
    /// <param name="signer">The signer.</param>
    /// <param name="integrity">Whether the document is as it was signed.</param>
    /// <param name="trusted">Whether the certificate is trusted.</param>
    /// <returns>The signature.</returns>
    private static DocumentSignature Signature(string signer, SignatureIntegrity integrity, bool trusted) => new(0, signer, string.Empty, null, string.Empty, integrity, trusted, string.Empty);

    /// <summary>Signatures whose check is decided beforehand.</summary>
    /// <param name="Signatures">The signatures found.</param>
    /// <param name="Failure">Why they cannot be checked, or <see langword="null"/> when they can.</param>
    private sealed record CheckedSignatures(DocumentSignature[] Signatures, Exception? Failure) : ISignatureSource
    {
        /// <inheritdoc/>
        public Core.Documents.IDocument Document => throw new NotSupportedException();

        /// <inheritdoc/>
        public int SignatureCount => Signatures.Length;

        /// <inheritdoc/>
        public RawSignature[] GetSignatures() => [];

        /// <inheritdoc/>
        public DocumentSignature[] ValidateSignatures(CancellationToken cancellationToken) => Failure is null ? Signatures : throw Failure;
    }

    /// <summary>A check that runs until it is cancelled.</summary>
    /// <param name="Started">Set once the check runs.</param>
    /// <param name="Stopped">Set once the check was cancelled.</param>
    private sealed record EndlessCheck(TaskCompletionSource Started, TaskCompletionSource Stopped) : ISignatureSource
    {
        /// <inheritdoc/>
        public Core.Documents.IDocument Document => throw new NotSupportedException();

        /// <inheritdoc/>
        public int SignatureCount => 0;

        /// <inheritdoc/>
        public RawSignature[] GetSignatures() => [];

        /// <inheritdoc/>
        public DocumentSignature[] ValidateSignatures(CancellationToken cancellationToken)
        {
            Started.SetResult();

            // Cancelling sets the wait handle before it runs registered callbacks, so a callback could be unregistered
            // before it runs. The wait's own result says whether the check was stopped.
            if (cancellationToken.WaitHandle.WaitOne(TimeSpan.FromMinutes(1)))
            {
                Stopped.SetResult();
            }

            throw new OperationCanceledException(cancellationToken);
        }
    }
}
