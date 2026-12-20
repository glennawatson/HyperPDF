// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Reactive;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Preferences;

/// <summary>One download at a time for a list of things kept on this computer, such as languages or voices: its progress, its outcome and a way to stop it.</summary>
[DebuggerDisplay("PackDownloadViewModel: Downloading={IsDownloading}")]
public sealed partial class PackDownloadViewModel : ReactiveObject, IDisposable, ILocalisationChildren
{
    /// <summary>Emits whether a download is running; enables Stop.</summary>
    private readonly IObservable<bool> _isDownloading;

    /// <summary>Brings the list up to date when a download starts and when it is over.</summary>
    private readonly Action _refresh;

    /// <summary>Stops the download in progress, or <see langword="null"/> when none runs; the download owns its cancellation source.</summary>
    private Action? _stop;

    /// <summary>The resource identity of the displayed StatusText.</summary>
    private LocalizedMessage _localizedStatusText = LocalizedMessage.Literal(string.Empty);

    /// <summary>Initializes a new instance of the <see cref="PackDownloadViewModel"/> class.</summary>
    /// <param name="refresh">Brings the list up to date when a download starts and when it is over.</param>
    internal PackDownloadViewModel(Action refresh)
    {
        _refresh = refresh;
        _isDownloading = this.WhenChanged(static vm => vm.IsDownloading);
    }

    /// <summary>Gets a value indicating whether something is downloading.</summary>
    [Reactive]
    public partial bool IsDownloading { get; private set; }

    /// <summary>Gets the download progress from 0 to 1.</summary>
    [Reactive]
    public partial double Progress { get; private set; }

    /// <summary>Gets the outcome of the last download or removal, for example "German downloaded.".</summary>
    public string StatusText => _localizedStatusText.Value ?? string.Empty;

    /// <summary>Stops a download in progress.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => Stop();

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    void ILocalisationChildren.Refresh(HashSet<object> visited) => this.RaisePropertyChanged(nameof(StatusText));

    /// <summary>Says how a download or removal went.</summary>
    /// <param name="message">The message, kept so a change of language can show it again.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Say(in LocalizedMessage message) => this.RaiseAndSetIfChanged(ref _localizedStatusText, message, nameof(StatusText));

    /// <summary>Downloads something, unless a download is already running.</summary>
    /// <param name="names">The names of what is downloaded, for the messages.</param>
    /// <param name="download">Starts the download, reporting the fraction done.</param>
    /// <returns>A cold signal that completes when the download is over, and ends the download when unsubscribed.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal IObservable<RxVoid> Run(string names, Func<IProgress<double>, IObservable<RxVoid>> download) =>
        Signal.Defer(() => IsDownloading
            ? Signal.Return(RxVoid.Default)
            : Signal.Using(static () => new CancellationDisposable(), stop => Start(names, download, stop)));

    /// <summary>Deletes something from this computer, and says how that went.</summary>
    /// <param name="name">The name of what is deleted, for the message.</param>
    /// <param name="remove">Deletes it.</param>
    internal void Remove(string name, Action remove)
    {
        try
        {
            remove();
            Say(LocalizedMessage.Format(UiText, "{0} removed.", name));
        }
        catch (IOException ex)
        {
            Say(LocalizedMessage.Format(UiText, "{0} could not be removed: {1}", name, ex.Message));
        }
        catch (UnauthorizedAccessException ex)
        {
            Say(LocalizedMessage.Format(UiText, "{0} could not be removed: {1}", name, ex.Message));
        }

        _refresh();
    }

    /// <summary>Starts a download that the stop command can end.</summary>
    /// <param name="names">The names of what is downloaded.</param>
    /// <param name="download">Starts the download.</param>
    /// <param name="stop">Ends the download.</param>
    /// <returns>A signal that completes when the download is over.</returns>
    private IObservable<RxVoid> Start(string names, Func<IProgress<double>, IObservable<RxVoid>> download, CancellationDisposable stop)
    {
        _stop = stop.Dispose;
        IsDownloading = true;
        Progress = 0;
        _refresh();
        Say(LocalizedMessage.Format(UiText, "Downloading {0}…", names));
        return download(new Progress<double>(fraction => Progress = fraction))
            .ThrowWhenCancelled(stop.Token)
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Do(_ => Say(LocalizedMessage.Format(UiText, "{0} downloaded.", names)))
            .Catch<RxVoid, Exception>(Failed)
            .Finally(End);
    }

    /// <summary>Says why the download did not finish, or passes on a failure that is not expected.</summary>
    /// <param name="error">The failure.</param>
    /// <returns>A signal that completes for an expected failure, or fails with the same error.</returns>
    private IObservable<RxVoid> Failed(Exception error)
    {
        if (error is not (OperationCanceledException or HttpRequestException or InvalidDataException or IOException or UnauthorizedAccessException))
        {
            return Signal.Throw<RxVoid>(error);
        }

        Say(error switch
        {
            OperationCanceledException => LocalizedMessage.Get(UiText, "The download stopped. Nothing was half saved; download again when you are ready."),
            HttpRequestException => LocalizedMessage.Format(UiText, "The download did not finish: {0}", error.Message),
            InvalidDataException => LocalizedMessage.Literal(error.Message),
            _ => LocalizedMessage.Format(UiText, "The download could not be saved: {0}", error.Message),
        });
        return Signal.Return(RxVoid.Default);
    }

    /// <summary>Puts the download controls back once the download is over.</summary>
    private void End()
    {
        _stop = null;
        IsDownloading = false;
        _refresh();
    }

    /// <summary>Stops the download in progress, keeping what already finished.</summary>
    [ReactiveCommand(CanExecute = nameof(_isDownloading))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Stop() => _stop?.Invoke();
}
