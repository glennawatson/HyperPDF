// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Settings;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;

namespace HyperPdf.ViewModels.Preferences;

/// <summary>The voices that read aloud on this computer, each to download or delete. Both happen at once, as they change files and not settings.</summary>
[DebuggerDisplay("VoicePacksViewModel: {Items.Length} voices")]
public sealed class VoicePacksViewModel : ReactiveObject, IDisposable, ILocalisationChildren
{
    /// <summary>The application services.</summary>
    private readonly AppServices _services;

    /// <summary>The download and the watch on voices changed elsewhere.</summary>
    private readonly MultipleDisposable _subscriptions = [];

    /// <summary>Initializes a new instance of the <see cref="VoicePacksViewModel"/> class.</summary>
    /// <param name="services">The application services.</param>
    internal VoicePacksViewModel(AppServices services)
    {
        _services = services;
        Downloads = new(Refresh);
        _subscriptions.Add(Downloads);

        // The Read Aloud bar can download a voice too.
        _subscriptions.Add(services.WhenChanged(static s => s.VoicesVersion).Skip(1).SubscribeSafe(_ => Refresh(), ErrorTrace.Write));
    }

    /// <summary>Gets the voices, created when first read.</summary>
    public VoicePackItemViewModel[] Items => field ??= CreateItems();

    /// <summary>Gets the download in progress and how the last one went.</summary>
    public PackDownloadViewModel Downloads { get; }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _subscriptions.Dispose();

    /// <inheritdoc/>
    void ILocalisationChildren.Refresh(HashSet<object> visited)
    {
        Refresh();
        LocalisationRefresh.RefreshCore(Items, visited);
        LocalisationRefresh.RefreshCore(Downloads, visited);
    }

    /// <summary>Downloads a voice.</summary>
    /// <param name="item">The voice.</param>
    /// <returns>A cold signal that completes when the download is over, and ends the download when unsubscribed.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal IObservable<RxVoid> Download(VoicePackItemViewModel item) =>
        Downloads.Run(item.Name, progress => _services.Speech.DownloadVoice(item.Choice, progress).ObserveOn(RxSchedulers.MainThreadScheduler).Do(_ => _services.TellVoicesChanged()));

    /// <summary>Deletes a voice from this computer.</summary>
    /// <param name="item">The voice.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Remove(VoicePackItemViewModel item) => Downloads.Remove(item.Name, () => _services.RemoveVoice(item.Choice));

    /// <summary>Creates a row for each voice.</summary>
    /// <returns>The rows.</returns>
    private VoicePackItemViewModel[] CreateItems()
    {
        VoicePackItemViewModel[] items =
        [
            new(this, SpeechEngineChoice.OnDevice, "MeloTTS", "Australian, British, American and Indian English"),
            new(this, SpeechEngineChoice.Kokoro, "Kokoro", "American and British English"),
        ];
        Refresh(items);
        return items;
    }

    /// <summary>Updates each voice's state and which buttons it offers.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Refresh() => Refresh(Items);

    /// <summary>Updates the given rows' state and which buttons they offer.</summary>
    /// <param name="items">The rows.</param>
    private void Refresh(ReadOnlySpan<VoicePackItemViewModel> items)
    {
        var speech = _services.Speech;
        var busy = Downloads.IsDownloading;
        foreach (var item in items)
        {
            item.Show(new(speech.SizeOf(item.Choice), speech.MissingBytesFor(item.Choice)), busy);
        }
    }
}
