// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Security.Cryptography;
using HyperPdf.Core.Settings;
using HyperPdf.Core.Signatures;
using HyperPdf.Core.Signatures.Signing;

namespace HyperPdf.ViewModels.Signing;

/// <summary>Checks signatures and words the result.</summary>
internal static class SignatureChecks
{
    /// <summary>Determines whether an exception is a signing failure to tell the user about, rather than a bug.</summary>
    /// <param name="exception">The exception.</param>
    /// <returns><see langword="true"/> for a damaged file, a certificate problem, a file error or an unreachable timestamp server.</returns>
    internal static bool IsSigningFailure(Exception exception) =>
        exception is InvalidDataException or SigningRefusedException or NotSupportedException or CryptographicException or IOException or UnauthorizedAccessException
            or HttpRequestException or TaskCanceledException or InvalidOperationException;

    /// <summary>Finds a remembered certificate by its file.</summary>
    /// <param name="remembered">The remembered certificates.</param>
    /// <param name="path">The file.</param>
    /// <returns>The index, or -1.</returns>
    internal static int IndexOf(List<RememberedCertificate> remembered, string path)
    {
        for (var i = 0; i < remembered.Count; i++)
        {
            if (string.Equals(remembered[i].Path, path, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Builds a concise one-line status summary for the signed-document bar.</summary>
    /// <param name="checkedSignatures">The checked signatures.</param>
    /// <returns>The summary, or empty when none are checked.</returns>
    internal static string BuildSummary(ObservableCollection<DocumentSignature> checkedSignatures)
    {
        if (checkedSignatures.Count == 0)
        {
            return string.Empty;
        }

        if (checkedSignatures.Count == 1)
        {
            var only = checkedSignatures[0];
            return only.SignerName.Length > 0 ? $"{only.SignerName}: {only.Summary}" : only.Summary;
        }

        var valid = 0;
        for (var i = 0; i < checkedSignatures.Count; i++)
        {
            if (checkedSignatures[i] is { Integrity: SignatureIntegrity.Intact, IsTrusted: true })
            {
                valid++;
            }
        }

        return valid == checkedSignatures.Count
            ? UiText.Format("All {0} signatures are valid and trusted.", checkedSignatures.Count)
            : UiText.Format("Checked {0} signatures ({1} valid and trusted).", checkedSignatures.Count, valid);
    }

    /// <summary>Validates signatures synchronously on the subscribed worker thread with cooperative cancellation on unsubscribe.</summary>
    /// <param name="source">The signature source.</param>
    /// <param name="observer">Receives the validated signatures.</param>
    /// <returns>A disposable that cancels verification when disposed.</returns>
    internal static CancellationDisposable RunVerify(ISignatureSource source, IObserver<DocumentSignature[]> observer)
    {
        var cancellation = new CancellationDisposable();
        try
        {
            var checkedSignatures = source.ValidateSignatures(cancellation.Token);
            if (!cancellation.Token.IsCancellationRequested)
            {
                observer.OnNext(checkedSignatures);
                observer.OnCompleted();
            }
        }
        catch (OperationCanceledException) when (cancellation.Token.IsCancellationRequested)
        {
            observer.OnCompleted();
        }
        catch (Exception error)
        {
            observer.OnError(error);
        }

        return cancellation;
    }
}
