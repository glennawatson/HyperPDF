// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Reactive;
using HyperPdf.Core.Updates;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Updates;

/// <summary>
/// Learns of new versions and puts them in place, as this copy of the viewer allows. A new version shows as a quiet button on the tool
/// bar and, once for each release, a banner the reader closes; nothing opens or downloads until the reader asks. Each window is its own
/// process and has its own.
/// </summary>
[DebuggerDisplay("UpdatesViewModel: {Stage}")]
public sealed partial class UpdatesViewModel : ReactiveObject, IDisposable, ILocalisationChildren
{
    /// <summary>The page listing every release, opened when no newer one is known.</summary>
    private static readonly Uri ReleasesPage = new("https://github.com/glennawatson/HyperPDF/releases");

    /// <summary>How long after the window opens the first look happens, so it does not compete with the documents opening.</summary>
    private static readonly TimeSpan FirstLookDelay = TimeSpan.FromSeconds(20);

    /// <summary>How often a viewer left open sees whether the day's look is due, or another window has made it.</summary>
    private static readonly TimeSpan WakePeriod = TimeSpan.FromHours(1);

    /// <summary>The services.</summary>
    private readonly AppServices _services;

    /// <summary>The checks and downloads, and this copy.</summary>
    private readonly UpdateSetup _setup;

    /// <summary>The looks the viewer makes by itself.</summary>
    private readonly MultipleDisposable _subscriptions = [];

    /// <summary>Emits whether an update can start; enables Install.</summary>
    private readonly IObservable<bool> _canInstall;

    /// <summary>Emits whether a download is running; enables Stop.</summary>
    private readonly IObservable<bool> _isDownloading;

    /// <summary>Emits whether a new version is in place; enables Restart.</summary>
    private readonly IObservable<bool> _canRestart;

    /// <summary>Emits whether a newer release is known; enables Skip.</summary>
    private readonly IObservable<bool> _hasOffer;

    /// <summary>Stops the download in progress, or <see langword="null"/> when none runs; the download owns its cancellation source.</summary>
    private Action? _stop;

    /// <summary>The resource identity of the displayed status.</summary>
    private LocalizedMessage _status = LocalizedMessage.Literal(string.Empty);

    /// <summary>Initializes a new instance of the <see cref="UpdatesViewModel"/> class.</summary>
    /// <param name="services">The application services.</param>
    public UpdatesViewModel(AppServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        _services = services;
        _setup = services.Updates;
        _canInstall = this.WhenChanged(static vm => vm.CanInstall);
        _isDownloading = this.WhenChanged(static vm => vm.IsDownloading);
        _canRestart = this.WhenChanged(static vm => vm.CanRestart);
        _hasOffer = this.WhenChanged(static vm => vm.HasOffer);
    }

    /// <summary>Gets the request to open a release's web page; the answer says whether the desktop took it.</summary>
    public Interaction<Uri, bool> OpenReleasePageInteraction { get; } = new();

    /// <summary>Gets the request to hand a downloaded installer to the system; the answer says whether the system took it.</summary>
    public Interaction<string, bool> OpenInstallerInteraction { get; } = new();

    /// <summary>Gets the request to close the window and start the new version in place of this one, given the program to start.</summary>
    public Interaction<string, RxVoid> RestartInteraction { get; } = new();

    /// <summary>Gets where the viewer is in learning of and putting in place a new version.</summary>
    [Reactive(nameof(IsOffered), nameof(IndicatorText), nameof(CanInstall), nameof(IsDownloading), nameof(IsChecking), nameof(CanRestart), nameof(IsBannerShown), nameof(BannerText))]
    public partial UpdateStage Stage { get; private set; }

    /// <summary>Gets the newer release, or <see langword="null"/> while none is known.</summary>
    [Reactive(nameof(IsOffered), nameof(CanInstall), nameof(HasOffer), nameof(HeadingText), nameof(IsBannerShown), nameof(BannerText))]
    public partial UpdateOffer? Offer { get; private set; }

    /// <summary>Gets the download's progress from 0 to 1.</summary>
    [Reactive]
    public partial double Progress { get; private set; }

    /// <summary>Gets a value indicating whether the tool bar shows that a new version is out: one is known and was not skipped, or one is in place.</summary>
    public bool IsOffered =>
        Offer is { } offer
        && (Stage == UpdateStage.Replaced
            || !ReleaseVersions.TryParse(_services.Settings.SkippedUpdateVersion, out var skipped)
            || ReleaseVersions.Compare(offer.Version, skipped) != 0);

    /// <summary>
    /// Gets a value indicating whether the banner above the documents tells of the new version. It shows once for each release, until
    /// the reader closes it or opens the update window; it never closes by itself, so it cannot vanish before it is read.
    /// </summary>
    public bool IsBannerShown =>
        IsOffered
        && (!ReleaseVersions.TryParse(_services.Settings.ClosedUpdateBannerVersion, out var closed) || ReleaseVersions.Compare(Offer!.Version, closed) != 0);

    /// <summary>Gets what the banner says.</summary>
    public string BannerText
    {
        get
        {
            if (Offer is not { } offer)
            {
                return string.Empty;
            }

            return Stage == UpdateStage.Replaced
                ? UiText.Format("Version {0} is in place. Restart the viewer to use it.", offer.Tag)
                : UiText.Format("Version {0} of Hyper PDF Viewer is out.", offer.Tag);
        }
    }

    /// <summary>Gets a value indicating whether a newer release is known.</summary>
    public bool HasOffer => Offer is not null;

    /// <summary>Gets a value indicating whether GitHub is being asked.</summary>
    public bool IsChecking => Stage == UpdateStage.Checking;

    /// <summary>Gets a value indicating whether the new version is downloading.</summary>
    public bool IsDownloading => Stage == UpdateStage.Downloading;

    /// <summary>Gets a value indicating whether the new version is in place, so the viewer can start again on it.</summary>
    public bool CanRestart => Stage == UpdateStage.Replaced;

    /// <summary>Gets a value indicating whether this copy can download and put in place the newer release by itself.</summary>
    public bool CanInstall =>
        Offer?.Asset is not null
        && _setup.Target.Route is UpdateRoute.SystemInstaller or UpdateRoute.ReplaceInPlace
        && Stage is UpdateStage.Available or UpdateStage.Failed or UpdateStage.InstallerOpened;

    /// <summary>Gets the tool bar button's text.</summary>
    public string IndicatorText => Stage == UpdateStage.Replaced ? UiText.Get("Restart to update") : UiText.Get("Update available");

    /// <summary>Gets the window's heading: the newer release, or the viewer's name while none is known.</summary>
    public string HeadingText => Offer is { } offer ? UiText.Format("Version {0} is out.", offer.Tag) : UiText.Get("Hyper PDF Viewer updates");

    /// <summary>Gets the running version.</summary>
    public string CurrentVersionText => UiText.Format("You have version {0}.", ReleaseVersions.ToText(_setup.Current));

    /// <summary>Gets how a new version reaches this copy.</summary>
    public string HowItUpdatesText => UpdateTexts.HowItUpdates(_setup.Target);

    /// <summary>Gets the text of the button that starts the update.</summary>
    public string InstallText => UpdateTexts.InstallButton(_setup.Target);

    /// <summary>Gets what happened last, for example that the download stopped.</summary>
    public string StatusText => _status.Value ?? string.Empty;

    /// <summary>
    /// Starts looking by itself while the reader allows it: shortly after the window opens, then each hour sees whether the day's look is
    /// due. GitHub is asked once a day for the whole computer, however many windows open, and once more an hour after a look that failed;
    /// at other times the list the last look kept is read. A build of a commit with no release never looks by itself, and a failed look says nothing, as the reader did not ask.
    /// </summary>
    public void StartLooking()
    {
        if (ReleaseVersions.IsLocalBuild(_setup.Current))
        {
            return;
        }

        _subscriptions.Add(
            Signal.Merge(
                    Signal.Timer(FirstLookDelay, RxSchedulers.MainThreadScheduler).Select(static _ => RxVoid.Default),
                    Signal.Interval(WakePeriod, RxSchedulers.MainThreadScheduler).Select(static _ => RxVoid.Default))
                .Where(_ => _services.Settings.CheckForUpdates && Stage is UpdateStage.Idle or UpdateStage.Newest or UpdateStage.Available or UpdateStage.Failed)
                .SwitchMap(_ => LookWhenDue())
                .SubscribeSafe(static _ => { }, ErrorTrace.Write));
    }

    /// <summary>Looks for a newer release because the reader asked, saying how that went; the look counts as the day's look.</summary>
    /// <returns>A cold signal that completes when the look is over.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<RxVoid> LookNow() =>
        Signal.Defer(() =>
        {
            UpdateLooks.Record(_setup.LookRecord, _setup.Clock.GetUtcNow());
            return Look(true);
        });

    /// <summary>Hides the banner for the release it tells of; the tool bar button stays.</summary>
    public void HideBanner()
    {
        if (!IsBannerShown)
        {
            return;
        }

        _services.Settings.ClosedUpdateBannerVersion = Offer!.Tag;
        _services.SaveSettings();
        this.RaisePropertyChanged(nameof(IsBannerShown));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _stop?.Invoke();
        _subscriptions.Dispose();
    }

    /// <inheritdoc/>
    void ILocalisationChildren.Refresh(HashSet<object> visited)
    {
        this.RaisePropertyChanged(nameof(StatusText));
        this.RaisePropertyChanged(nameof(IndicatorText));
        this.RaisePropertyChanged(nameof(HeadingText));
        this.RaisePropertyChanged(nameof(CurrentVersionText));
        this.RaisePropertyChanged(nameof(HowItUpdatesText));
        this.RaisePropertyChanged(nameof(InstallText));
        this.RaisePropertyChanged(nameof(BannerText));
    }

    /// <summary>Makes the day's look when it is due and no other window has claimed it, and otherwise reads the list the last look kept.</summary>
    /// <returns>A cold signal that completes when the look or the read is over.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal IObservable<RxVoid> LookWhenDue() =>
        Signal.Defer(() => UpdateLooks.TryClaim(_setup.LookRecord, _setup.Clock.GetUtcNow()) ? Look(false) : Remember());

    /// <summary>Looks for a newer release.</summary>
    /// <param name="asked">Whether the reader asked, which decides whether the outcome is told.</param>
    /// <returns>A cold signal that completes when the look is over.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> Look(bool asked) =>
        Signal.Defer(() =>
        {
            var before = Stage;
            Stage = UpdateStage.Checking;
            if (asked)
            {
                Say(LocalizedMessage.Get(UiText, "Looking for a new version…"));
            }

            return _setup.Check(_setup.Current, _setup.Target)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Do(offer => Take(offer, asked))
                .Select(static _ => RxVoid.Default)
                .Catch<RxVoid, Exception>(error =>
                {
                    // The look did not finish, so one more look is allowed an hour later that day.
                    UpdateLooks.RecordFailure(_setup.LookRecord);
                    return LookFailed(error, asked, before);
                });
        });

    /// <summary>Offers a newer release from the list the last look kept, which may have been made by another window.</summary>
    /// <returns>A cold signal that completes when the list is read.</returns>
    private IObservable<RxVoid> Remember()
    {
        var before = Stage;
        return _setup.Remembered(_setup.Current, _setup.Target)
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Do(offer =>
            {
                if (offer is not null && (Offer is not { } known || ReleaseVersions.Compare(offer.Version, known.Version) != 0))
                {
                    Take(offer, false);
                }
            })
            .Select(static _ => RxVoid.Default)
            .Catch<RxVoid, Exception>(error => LookFailed(error, false, before));
    }

    /// <summary>Takes what the look found.</summary>
    /// <param name="offer">The newer release, or <see langword="null"/> when the running one is the newest.</param>
    /// <param name="asked">Whether the reader asked.</param>
    private void Take(UpdateOffer? offer, bool asked)
    {
        Offer = offer;
        Stage = offer is null ? UpdateStage.Newest : UpdateStage.Available;
        if (offer is not null)
        {
            Say(offer.Asset is null && _setup.Target.Route is UpdateRoute.SystemInstaller or UpdateRoute.ReplaceInPlace
                ? LocalizedMessage.Get(UiText, "This release has no checked file for this computer yet. Download it from its release page.")
                : LocalizedMessage.Literal(string.Empty));
        }
        else if (asked)
        {
            Say(LocalizedMessage.Get(UiText, "You have the newest version."));
        }
    }

    /// <summary>Says why a look did not finish, when the reader asked, or passes on a failure that is not expected.</summary>
    /// <param name="error">The failure.</param>
    /// <param name="asked">Whether the reader asked.</param>
    /// <param name="before">The stage before the look, which a look the reader did not ask for goes back to.</param>
    /// <returns>A signal that completes for an expected failure, or fails with the same error.</returns>
    private IObservable<RxVoid> LookFailed(Exception error, bool asked, UpdateStage before)
    {
        if (error is not (HttpRequestException or InvalidDataException or OperationCanceledException or IOException))
        {
            return Signal.Throw<RxVoid>(error);
        }

        Stage = asked ? UpdateStage.Failed : before;
        if (asked)
        {
            Say(LocalizedMessage.Format(UiText, "Could not look for a new version: {0}", error.Message));
        }

        return Signal.Return(RxVoid.Default);
    }

    /// <summary>Downloads the newer release and puts it in place, or hands it to the system's installer.</summary>
    /// <returns>A cold signal that completes when the update is over, and stops the download when unsubscribed.</returns>
    [ReactiveCommand(CanExecute = nameof(_canInstall))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> Install() =>
        Signal.Defer(() => Offer is { Asset: { } asset } offer
            ? Signal.Using(static () => new CancellationDisposable(), stop => Fetch(offer, asset, stop))
            : Signal.Return(RxVoid.Default));

    /// <summary>Downloads a release file that the stop command can end, then uses it.</summary>
    /// <param name="offer">The release.</param>
    /// <param name="asset">Its file for this copy.</param>
    /// <param name="stop">Ends the download.</param>
    /// <returns>A signal that completes when the update is over.</returns>
    private IObservable<RxVoid> Fetch(UpdateOffer offer, UpdateAsset asset, CancellationDisposable stop)
    {
        _stop = stop.Dispose;
        Stage = UpdateStage.Downloading;
        Progress = 0;
        Say(LocalizedMessage.Format(UiText, "Downloading version {0}…", offer.Tag));
        UpdateDownloads.Clear(_setup.DownloadFolder);
        return _setup.Download(asset, _setup.DownloadFolder, new Progress<double>(fraction => Progress = fraction))
            .ThrowWhenCancelled(stop.Token)
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .SwitchMap(path => Use(offer, path))
            .Catch<RxVoid, Exception>(InstallFailed)
            .Finally(() => _stop = null);
    }

    /// <summary>Puts a checked download in place of this copy, or hands it to the system's installer.</summary>
    /// <param name="offer">The release.</param>
    /// <param name="path">The checked download.</param>
    /// <returns>A signal that completes once it is used.</returns>
    private IObservable<RxVoid> Use(UpdateOffer offer, string path)
    {
        if (_setup.Target.Route != UpdateRoute.ReplaceInPlace)
        {
            return OpenInstallerInteraction.Handle(path).ToSignal()
                .Do(opened => Opened(opened, path))
                .Select(static _ => RxVoid.Default);
        }

        var target = _setup.Target;
        var replace = _setup.Replace;
        return Signal.FromAsync(async token =>
            {
                await replace(target, path, token).ConfigureAwait(false);
                return RxVoid.Default;
            })
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Do(_ =>
            {
                Stage = UpdateStage.Replaced;
                Say(LocalizedMessage.Format(UiText, "Version {0} is in place. It starts the next time you open the viewer, or choose Restart now.", offer.Tag));
            });
    }

    /// <summary>Says whether the system's installer took the download.</summary>
    /// <param name="opened">Whether it did.</param>
    /// <param name="path">The download.</param>
    private void Opened(bool opened, string path)
    {
        Stage = UpdateStage.InstallerOpened;
        Say(opened
            ? LocalizedMessage.Get(UiText, "The installer is open. Follow its steps to finish the update.")
            : LocalizedMessage.Format(UiText, "The installer could not be opened. It is saved at {0}.", path));
    }

    /// <summary>Says why the update did not finish, or passes on a failure that is not expected.</summary>
    /// <param name="error">The failure.</param>
    /// <returns>A signal that completes for an expected failure, or fails with the same error.</returns>
    private IObservable<RxVoid> InstallFailed(Exception error)
    {
        if (error is not (OperationCanceledException or HttpRequestException or InvalidDataException or IOException or UnauthorizedAccessException))
        {
            return Signal.Throw<RxVoid>(error);
        }

        Stage = error is OperationCanceledException ? UpdateStage.Available : UpdateStage.Failed;
        Say(error switch
        {
            OperationCanceledException => LocalizedMessage.Get(UiText, "The download stopped. Nothing was changed."),
            HttpRequestException => LocalizedMessage.Format(UiText, "The download did not finish: {0}", error.Message),
            InvalidDataException => LocalizedMessage.Literal(error.Message),
            _ => LocalizedMessage.Format(UiText, "The update could not be put in place: {0}", error.Message),
        });
        return Signal.Return(RxVoid.Default);
    }

    /// <summary>Stops the download in progress.</summary>
    [ReactiveCommand(CanExecute = nameof(_isDownloading))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Stop() => _stop?.Invoke();

    /// <summary>Looks again for a newer release.</summary>
    /// <returns>A cold signal that completes when the look is over.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> LookAgain() => LookNow();

    /// <summary>Opens the newer release's web page, or the list of releases while none is known.</summary>
    /// <returns>A cold signal that completes once the desktop answered.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> OpenReleasePage() =>
        OpenReleasePageInteraction.Handle(Offer?.ReleasePage ?? ReleasesPage).ToSignal()
            .Do(opened =>
            {
                if (!opened)
                {
                    Say(LocalizedMessage.Format(UiText, "No web browser opened. The release is at {0}", (Offer?.ReleasePage ?? ReleasesPage).AbsoluteUri));
                }
            })
            .Select(static _ => RxVoid.Default);

    /// <summary>Stops offering the newer release on the tool bar; a later release is offered again.</summary>
    [ReactiveCommand(CanExecute = nameof(_hasOffer))]
    private void Skip()
    {
        if (Offer is not { } offer)
        {
            return;
        }

        _services.Settings.SkippedUpdateVersion = offer.Tag;
        _services.SaveSettings();
        this.RaisePropertyChanged(nameof(IsOffered));
        this.RaisePropertyChanged(nameof(IsBannerShown));
        Say(LocalizedMessage.Format(UiText, "Version {0} will not be offered again. Help, Check for Updates still shows it.", offer.Tag));
    }

    /// <summary>Closes the banner for the release it tells of.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void CloseBanner() => HideBanner();

    /// <summary>Closes the window and starts the new version in its place.</summary>
    /// <returns>A cold signal that completes once the window answered.</returns>
    [ReactiveCommand(CanExecute = nameof(_canRestart))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> Restart() => RestartInteraction.Handle(_setup.Target.ReplacedPath).ToSignal();

    /// <summary>Says what happened.</summary>
    /// <param name="message">The message, kept so a change of language can show it again.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Say(in LocalizedMessage message) => this.RaiseAndSetIfChanged(ref _status, message, nameof(StatusText));
}
