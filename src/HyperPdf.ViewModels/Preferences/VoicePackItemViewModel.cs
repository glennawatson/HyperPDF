// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Settings;
using HyperPdf.ViewModels.Reading;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Preferences;

/// <summary>One voice in the list of voices that run on this computer: whether it is here, and buttons to download or delete it.</summary>
[DebuggerDisplay("VoicePackItemViewModel: {Name} downloaded={IsDownloaded}")]
public sealed partial class VoicePackItemViewModel : ReactiveObject, ILocalisationChildren
{
    /// <summary>The list that owns this voice and does the downloading.</summary>
    private readonly VoicePacksViewModel _owner;

    /// <summary>The accents the voice speaks with, before translation.</summary>
    private readonly string _accents;

    /// <summary>Emits whether the voice can be downloaded now; enables Download.</summary>
    private readonly IObservable<bool> _canDownload;

    /// <summary>Emits whether the voice can be deleted now; enables Remove.</summary>
    private readonly IObservable<bool> _canRemove;

    /// <summary>Initializes a new instance of the <see cref="VoicePackItemViewModel"/> class.</summary>
    /// <param name="owner">The list that owns this voice.</param>
    /// <param name="engine">The engine that speaks with it.</param>
    /// <param name="name">The voice's name, which is not translated.</param>
    /// <param name="accents">The accents it speaks with, before translation.</param>
    internal VoicePackItemViewModel(VoicePacksViewModel owner, SpeechEngineChoice engine, string name, string accents)
    {
        _owner = owner;
        _accents = accents;
        Name = name;
        Choice = new() { SpeechEngine = engine };
        _canDownload = this.WhenChanged(static vm => vm.CanDownload);
        _canRemove = this.WhenChanged(static vm => vm.CanRemove);
    }

    /// <summary>Gets the voice's name.</summary>
    public string Name { get; }

    /// <summary>Gets the accents the voice speaks with.</summary>
    public string Accents => UiText.Get(_accents);

    /// <summary>Gets a value indicating whether the whole voice is on this computer.</summary>
    [Reactive]
    public partial bool IsDownloaded { get; private set; }

    /// <summary>Gets a short status, for example "On this computer, 170 MB".</summary>
    [Reactive]
    public partial string StatusText { get; private set; } = string.Empty;

    /// <summary>Gets a value indicating whether Download is offered: some of the voice is missing and nothing is downloading.</summary>
    [Reactive]
    public partial bool CanDownload { get; private set; }

    /// <summary>Gets a value indicating whether Remove is offered: some of the voice is here and nothing is downloading.</summary>
    [Reactive]
    public partial bool CanRemove { get; private set; }

    /// <summary>Gets settings that choose this voice.</summary>
    internal AppSettings Choice { get; }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    void ILocalisationChildren.Refresh(HashSet<object> visited) => this.RaisePropertyChanged(nameof(Accents));

    /// <summary>Shows how much of the voice is on this computer.</summary>
    /// <param name="size">The voice's size.</param>
    /// <param name="busy">Whether something is downloading, so nothing else can start.</param>
    internal void Show(in VoicePackSize size, bool busy)
    {
        IsDownloaded = size.IsDownloaded;
        CanDownload = !size.IsDownloaded && !busy;
        CanRemove = size.IsStarted && !busy;
        StatusText = size.IsDownloaded
            ? UiText.Format("On this computer, {0}", ReadAloudWords.Megabytes(size.Bytes))
            : UiText.Format("Not downloaded, about {0}", ReadAloudWords.Megabytes(size.Missing));
    }

    /// <summary>Downloads this voice.</summary>
    /// <returns>A signal that completes when the download is over.</returns>
    [ReactiveCommand(CanExecute = nameof(_canDownload))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> Download() => _owner.Download(this);

    /// <summary>Deletes this voice from this computer.</summary>
    [ReactiveCommand(CanExecute = nameof(_canRemove))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Remove() => _owner.Remove(this);
}
