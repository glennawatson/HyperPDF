// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Settings;
using HyperPdf.Core.Signatures;
using HyperPdf.Core.Signatures.Signing;
using HyperPdfLibrary;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Signing;

/// <summary>
/// A tab's digital signatures. Signatures are only checked when the user asks, because checking trust may look up
/// certificate revocation online; the check runs off the UI thread.
/// </summary>
[DebuggerDisplay("SignaturesViewModel: {SignatureCount} signatures")]
public sealed partial class SignaturesViewModel : ReactiveObject, ILocalisationChildren
{
    /// <summary>The owning tab.</summary>
    private readonly DocumentTabViewModel _owner;

    /// <summary>The application services.</summary>
    private readonly AppServices _services;

    /// <summary>Initializes a new instance of the <see cref="SignaturesViewModel"/> class.</summary>
    /// <param name="owner">The owning tab.</param>
    /// <param name="services">The application services.</param>
    public SignaturesViewModel(DocumentTabViewModel owner, AppServices services) => (_owner, _services) = (owner, services);

    /// <summary>Gets the interaction showing the "Sign with Certificate" window; the output says whether to sign.</summary>
    public Interaction<CertificateSignViewModel, bool> CertificateSignInteraction { get; } = new();

    /// <summary>Gets the interaction asking the view to show the checked signatures.</summary>
    public Interaction<SignaturesViewModel, RxVoid> ShowInteraction { get; } = new();

    /// <summary>Gets the checked signatures.</summary>
    public ObservableCollection<DocumentSignature> Signatures { get; } = [];

    /// <summary>Gets the number of signatures in the document.</summary>
    [Reactive(nameof(IsSigned), nameof(BarText))]
    public partial int SignatureCount { get; private set; }

    /// <summary>Gets a value indicating whether a check is running.</summary>
    [Reactive(nameof(BarText), nameof(CanShowDetails))]
    public partial bool IsChecking { get; private set; }

    /// <summary>Gets a short one-line summary of the checked signatures for the signed-document bar, or empty before checking.</summary>
    [Reactive(nameof(BarText), nameof(IsChecked), nameof(CanShowDetails))]
    public partial string StatusSummary { get; private set; } = string.Empty;

    /// <summary>Gets a value indicating whether the document has a signature.</summary>
    public bool IsSigned => SignatureCount > 0;

    /// <summary>Gets a value indicating whether a check has found something.</summary>
    public bool IsChecked => StatusSummary.Length > 0;

    /// <summary>Gets a value indicating whether the check's findings can be shown.</summary>
    public bool CanShowDetails => IsChecked && !IsChecking;

    /// <summary>Gets what the signed-document bar says: that it is signed, that it is being checked, or what was found.</summary>
    public string BarText => IsChecking switch
    {
        true => UiText.Get("Checking the signatures…"),
        false when IsChecked => StatusSummary,
        false when SignatureCount == 1 => UiText.Get("This document is digitally signed."),
        _ => UiText.Format("This document has {0} digital signatures.", SignatureCount),
    };

    /// <summary>Gets the document's file name, for the window title.</summary>
    public string FileName => _owner.FileName;

    /// <summary>Counts the document's signatures; called when the document loads.</summary>
    public void Refresh()
    {
        SignatureCount = DocumentFeature<ISignatureSource>.Get(_owner.TryGetDocument())?.SignatureCount ?? 0;
        Signatures.Clear();
        StatusSummary = string.Empty;
    }

    /// <inheritdoc/>
    void ILocalisationChildren.Refresh(HashSet<object> visited)
    {
        StatusSummary = BuildSummary(Signatures);
        this.RaisePropertyChanged(nameof(BarText));
        LocalisationRefresh.RefreshCore(_owner, visited);
        LocalisationRefresh.RefreshCore(_services, visited);
    }

    /// <summary>Asks the signatures window to close.</summary>
    [ReactiveCommand]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static void Close()
    {
    }

    /// <summary>Determines whether an exception is a signing failure to tell the user about, rather than a bug.</summary>
    /// <param name="exception">The exception.</param>
    /// <returns><see langword="true"/> for a damaged file, a certificate problem, a file error or an unreachable timestamp server.</returns>
    private static bool IsSigningFailure(Exception exception) =>
        exception is InvalidDataException or SigningRefusedException or NotSupportedException or CryptographicException or IOException or UnauthorizedAccessException
            or HttpRequestException or TaskCanceledException or InvalidOperationException;

    /// <summary>Finds a remembered certificate by its file.</summary>
    /// <param name="remembered">The remembered certificates.</param>
    /// <param name="path">The file.</param>
    /// <returns>The index, or -1.</returns>
    private static int IndexOf(List<RememberedCertificate> remembered, string path)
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
    private static string BuildSummary(ObservableCollection<DocumentSignature> checkedSignatures)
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
    private static CancellationDisposable RunVerify(ISignatureSource source, IObserver<DocumentSignature[]> observer)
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

    /// <summary>
    /// Saves the user's remember choices from the window: certificates they forgot are dropped even when they cancelled,
    /// and the certificate they signed with is remembered only when they ticked the box. Only the file, the name it
    /// holds and its fingerprint are kept.
    /// </summary>
    /// <param name="request">The window's state.</param>
    /// <param name="certificate">The certificate signed with, or <see langword="null"/> when the user cancelled.</param>
    private void UpdateRemembered(CertificateSignViewModel request, X509Certificate2? certificate)
    {
        var remembered = _services.Settings.RememberedCertificates;
        var changed = !remembered.SequenceEqual(request.Remembered);
        remembered.Clear();
        remembered.AddRange(request.Remembered);
        if (certificate is not null)
        {
            var index = IndexOf(remembered, request.CertificatePath);
            if (index >= 0)
            {
                remembered.RemoveAt(index);
                changed = true;
            }

            if (request.Remember)
            {
                // Most recently used first, so it is offered next time.
                remembered.Insert(0, new(request.CertificatePath, certificate.GetNameInfo(X509NameType.SimpleName, false), certificate.Thumbprint));
                changed = true;
            }
        }

        if (changed)
        {
            _services.SaveSettings();
        }
    }

    /// <summary>Asks for the certificate and where to save, signs a copy off the UI thread and opens it.</summary>
    /// <returns>A signal that ends when the copy is saved, signing failed or the choice was given up; unsubscribing stops signing, including waiting for the timestamp server.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> SignWithCertificate()
    {
        // The preview asks the tab for its document each time, so a reload while the window is open does not leave it on a closed one.
        var folder = _owner.Folder.Length > 0 ? _owner.Folder : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var suggested = Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(_owner.FileName)}-signed.pdf");
        var request = new CertificateSignViewModel(
            [.._services.Settings.RememberedCertificates],
            Math.Max(0, _owner.CurrentPageIndex),
            r => PdfSigner.Preview(_owner.TryGetDocument(), r),
            _services.Settings.TimestampServer) { DestinationPath = suggested };
        return CertificateSignInteraction.Handle(request).ToSignal()
            .SwitchMap(accepted => UseCertificate(request, accepted))
            .Finally(request.Dispose);
    }

    /// <summary>Takes the chosen certificate and writes the signed copy to the chosen destination.</summary>
    /// <param name="request">The signing window.</param>
    /// <param name="accepted">Whether the window was accepted.</param>
    /// <returns>A signal that ends when the copy is saved or the choice was given up.</returns>
    private IObservable<RxVoid> UseCertificate(CertificateSignViewModel request, bool accepted)
    {
        var certificate = accepted ? request.TakeCertificate() : null;
        UpdateRemembered(request, certificate);
        return certificate is null
            ? Signal.Return(RxVoid.Default)
            : Signal.Using(() => certificate, key => ChooseDestination(request, key));
    }

    /// <summary>Uses the destination chosen inside the certificate dialog, or asks where to save when none was filled in.</summary>
    /// <param name="request">The signing window.</param>
    /// <param name="certificate">The certificate to sign with.</param>
    /// <returns>A signal that ends when the copy is saved or the choice was given up.</returns>
    private IObservable<RxVoid> ChooseDestination(CertificateSignViewModel request, X509Certificate2 certificate)
    {
        if (!string.IsNullOrWhiteSpace(request.DestinationPath))
        {
            return _owner.TryGetDocument() is { } openDocument
                ? Sign(request, certificate, openDocument, request.DestinationPath)
                : Signal.Return(RxVoid.Default);
        }

        var suggested = $"{Path.GetFileNameWithoutExtension(_owner.FileName)}-signed.pdf";
        return _owner.SaveAsInteraction.Handle(suggested).ToSignal()
            .SwitchMap(destination => _owner.TryGetDocument() is { } document && !string.IsNullOrEmpty(destination)
                ? Sign(request, certificate, document, destination)
                : Signal.Return(RxVoid.Default));
    }

    /// <summary>Signs a copy of the document on the pool and writes it to the chosen place.</summary>
    /// <param name="request">The signing window.</param>
    /// <param name="certificate">The certificate to sign with.</param>
    /// <param name="document">The document, signed with its unsaved edits; the open document is not changed.</param>
    /// <param name="destination">Where the copy goes.</param>
    /// <returns>A signal that ends when the copy is saved, or the notice says why it was not.</returns>
    private IObservable<RxVoid> Sign(CertificateSignViewModel request, X509Certificate2 certificate, IDocument document, string destination)
    {
        var signing = request.BuildRequest(TimeProvider.System.GetUtcNow());

        // Building and signing the file is CPU work, so it starts on the pool; the library signs and writes with real async I/O,
        // which is the one task here, and the timestamp request awaits inside it.
        return Signal.Defer(() =>
            {
                var timestamper = TimestampServers.Create(_services.Settings.TimestampServer);
                return PdfSigner.Sign(document, certificate, signing, timestamper);
            })
            .SubscribeOn(TaskPoolSequencer.Default)
            .SwitchMap(signed => SignedCopyFile.Write(signed, destination).Select(_ => signed))
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Select(signed => Saved(signed, destination))
            .Catch<RxVoid, Exception>(SigningFailed);
    }

    /// <summary>Says the signed copy was saved and opens it.</summary>
    /// <param name="signed">What the signer did.</param>
    /// <param name="destination">Where the copy went.</param>
    /// <returns>The completion value.</returns>
    private RxVoid Saved(SigningOutcome signed, string destination)
    {
        // Notes tell the user what the signer changed or could not do, such as a missing timestamp or a repair.
        _owner.SetNotice(LocalizedMessage.Format(UiText, "Signed copy saved as {0}.{1}", Path.GetFileName(destination), SignedCopyFile.NotesSuffix(signed)));
        _services.RequestOpen(destination);
        return RxVoid.Default;
    }

    /// <summary>Says why signing failed, or passes on a failure that is not expected.</summary>
    /// <param name="error">The failure.</param>
    /// <returns>A signal that ends for an expected failure, or fails with the same error.</returns>
    private IObservable<RxVoid> SigningFailed(Exception error)
    {
        var expected = IsSigningFailure(error);
        if (expected)
        {
            _owner.SetNotice(LocalizedMessage.Format(UiText, "Could not sign: {0}", CopyFailure.Message(error)));
        }

        return expected ? Signal.Return(RxVoid.Default) : Signal.Throw<RxVoid>(error);
    }

    /// <summary>Checks every signature on the pool and updates the in-window status bar without opening a dialog.</summary>
    /// <returns>A signal that ends when the check completes.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> CheckInline() => VerifyOnPool();

    /// <summary>Opens the full signatures window for the already-checked signatures.</summary>
    /// <returns>A signal that ends when the window closes.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> ShowDetails() => ShowInteraction.Handle(this).ToSignal();

    /// <summary>Checks every signature on the pool, then shows the results.</summary>
    /// <returns>A signal that ends when the results window is closed.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> Check() =>
        VerifyOnPool().SwitchMap(_ => ShowInteraction.Handle(this).ToSignal());

    /// <summary>Runs signature verification off the UI thread and stores the checked results.</summary>
    /// <returns>A signal that completes on the main thread when verification finishes.</returns>
    private IObservable<RxVoid> VerifyOnPool()
    {
        if (DocumentFeature<ISignatureSource>.Get(_owner.TryGetDocument()) is not { } source)
        {
            return Signal.Return(RxVoid.Default);
        }

        IsChecking = true;
        return Signal.Create<DocumentSignature[]>(observer => RunVerify(source, observer))
            .SubscribeOn(TaskPoolSequencer.Default)
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Catch<DocumentSignature[], Exception>(VerificationFailed)
            .Do(ShowChecked)
            .Select(static _ => RxVoid.Default)
            .Finally(StopChecking);
    }

    /// <summary>Reports expected document or cryptographic failures during signature verification without crashing the command.</summary>
    /// <param name="error">The failure.</param>
    /// <returns>An empty signature list for expected failures, or rethrows unexpected ones.</returns>
    private IObservable<DocumentSignature[]> VerificationFailed(Exception error)
    {
        var expected = error is PdfException or InvalidDataException or CryptographicException or IOException or ObjectDisposedException;
        if (expected)
        {
            _owner.SetNotice(LocalizedMessage.Format(UiText, "Could not check signatures: {0}", CopyFailure.Message(error)));
        }

        return expected ? Signal.Return(Array.Empty<DocumentSignature>()) : Signal.Throw<DocumentSignature[]>(error);
    }

    /// <summary>Shows the checked signatures and ends the check.</summary>
    /// <param name="checkedSignatures">The checked signatures.</param>
    private void ShowChecked(DocumentSignature[] checkedSignatures)
    {
        Signatures.Clear();
        foreach (var signature in checkedSignatures)
        {
            Signatures.Add(signature);
        }

        StatusSummary = BuildSummary(Signatures);
        IsChecking = false;
    }

    /// <summary>Ends the check, even when it failed.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void StopChecking() => IsChecking = false;
}
