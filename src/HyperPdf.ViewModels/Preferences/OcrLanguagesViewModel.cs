// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using HyperPdf.Core;
using HyperPdf.Core.Ocr;
using HyperPdf.Core.Settings;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.Primitives.Signals;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Preferences;

/// <summary>
/// The text recognition languages: every language pack offered, which are on this computer, and which are used. Which are used is a
/// setting, so in Preferences it is kept when the window's choices are applied. Downloading and deleting a pack happen at once.
/// </summary>
[DebuggerDisplay("OcrLanguagesViewModel: {Downloads.IsDownloading}")]
public sealed partial class OcrLanguagesViewModel : ReactiveObject, IDisposable, ILocalisationChildren
{
    /// <summary>The application services.</summary>
    private readonly AppServices _services;

    /// <summary>The settings the ticked languages are written to.</summary>
    private readonly AppSettings _settings;

    /// <summary>Tells the window that a choice changed.</summary>
    private readonly Action _changed;

    /// <summary>The download and the subscriptions following each language's tick box.</summary>
    private readonly MultipleDisposable _subscriptions = [];

    /// <summary>Language codes in the settings that the catalogue does not offer, kept so they are not lost.</summary>
    private readonly List<string> _otherCodes = [];

    /// <summary>Initializes a new instance of the <see cref="OcrLanguagesViewModel"/> class.</summary>
    /// <param name="services">The application services, whose settings the ticked languages are saved to at once.</param>
    public OcrLanguagesViewModel(AppServices services)
        : this(services, Required.Value(services).Settings, services.SaveSettings)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="OcrLanguagesViewModel"/> class over settings that may not be the ones in use.</summary>
    /// <param name="services">The application services.</param>
    /// <param name="settings">The settings the ticked languages are read from and written to.</param>
    /// <param name="changed">Tells the window that a choice changed.</param>
    internal OcrLanguagesViewModel(AppServices services, AppSettings settings, Action changed)
    {
        _services = services;
        _settings = settings;
        _changed = changed;
        foreach (var code in OcrLanguageCatalog.Parse(settings.OcrLanguage))
        {
            if (OcrLanguageCatalog.Find(code) is null)
            {
                _otherCodes.Add(code);
            }
        }

        IsEngineInstalled = services.Ocr.IsEngineInstalled();
        Downloads = new(Refresh);

        // Closing the window stops a download in progress.
        _subscriptions.Add(Downloads);
    }

    /// <summary>Gets every language offered, English first, created when first read.</summary>
    public OcrLanguageItemViewModel[] Items => field ??= CreateItems();

    /// <summary>Gets the download in progress and how the last one went.</summary>
    public PackDownloadViewModel Downloads { get; }

    /// <summary>Gets a value indicating whether the text recogniser can run on this computer.</summary>
    public bool IsEngineInstalled { get; }

    /// <summary>Gets a note on where packs come from and where they are kept, or that the recogniser could not start.</summary>
    public string Note => IsEngineInstalled
        ? UiText.Get("English is included. Other languages download from the Tesseract project on GitHub when you choose them, ")
        + UiText.Format("and are kept on this computer in {0}. Recognised text never leaves this computer.", _services.Ocr.LanguageDirectory)
        : OcrSetup.EngineUnavailableText;

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _subscriptions.Dispose();

    /// <inheritdoc/>
    void ILocalisationChildren.Refresh(HashSet<object> visited)
    {
        this.RaisePropertyChanged(nameof(Items));
        this.RaisePropertyChanged(nameof(Note));
        LocalisationRefresh.RefreshCore(Downloads, visited);
        LocalisationRefresh.RefreshCore(_services, visited);
    }

    /// <summary>Downloads a language's pack.</summary>
    /// <param name="pack">The pack.</param>
    /// <returns>A cold signal that completes when the download is over, and ends the download when unsubscribed.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal IObservable<RxVoid> Download(OcrLanguagePack pack) =>
        Downloads.Run(OcrLanguageText.DescribePacks([pack]), progress => _services.Ocr.Download([pack], progress));

    /// <summary>Deletes a language's downloaded pack.</summary>
    /// <param name="item">The language.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Remove(OcrLanguageItemViewModel item) => Downloads.Remove(item.Name, () => _services.Ocr.Remove(item.Pack));

    /// <summary>Deletes the downloaded packs of languages that are not ticked, to free the space they take.</summary>
    [ReactiveCommand]
    private void RemoveUnticked()
    {
        foreach (var item in Items)
        {
            if (item.IsDownloaded && !item.IsSelected && item.CanRemove)
            {
                Remove(item);
            }
        }
    }

    /// <summary>Creates a row for each language offered, ticking the chosen ones, and follows each tick box.</summary>
    /// <returns>The rows.</returns>
    private OcrLanguageItemViewModel[] CreateItems()
    {
        var chosen = OcrLanguageCatalog.Parse(_settings.OcrLanguage);
        var items = new OcrLanguageItemViewModel[OcrLanguageCatalog.Packs.Length];
        for (var i = 0; i < items.Length; i++)
        {
            var pack = OcrLanguageCatalog.Packs[i];
            items[i] = new(this, pack, chosen.Contains(pack.Code));
        }

        Refresh(items);

        // A tick or untick on any row writes the chosen languages to the settings.
        _subscriptions.Add(
            Signal.Merge(Array.ConvertAll(items, static item => item.WhenChanged(static row => row.IsSelected).Skip(1)))
                .SubscribeSafe(_ => TakeSelection(), ErrorTrace.Write));
        return items;
    }

    /// <summary>Updates each language's status and which buttons it offers.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Refresh() => Refresh(Items);

    /// <summary>Updates the given rows' status and which buttons they offer.</summary>
    /// <param name="items">The rows.</param>
    private void Refresh(ReadOnlySpan<OcrLanguageItemViewModel> items)
    {
        var setup = _services.Ocr;
        var busy = Downloads.IsDownloading;
        foreach (var item in items)
        {
            var downloaded = setup.IsDownloaded(item.Pack);
            var bundled = !downloaded && setup.IsBundled(item.Pack.Code);
            var onComputer = !downloaded && !bundled && setup.HasLanguage(item.Pack.Code);
            item.IsDownloaded = downloaded;
            item.CanDownload = !downloaded && !bundled && !onComputer && !busy;
            item.CanRemove = downloaded && !busy;
            item.SetStatusText(LocalizedMessage.Literal(OcrLanguageText.DescribeState(downloaded, bundled, onComputer, item.Pack)));
        }
    }

    /// <summary>Writes the ticked languages to the settings, in list order, keeping any languages the list does not offer.</summary>
    private void TakeSelection()
    {
        var codes = new List<string>(Items.Length + _otherCodes.Count);
        foreach (var item in Items)
        {
            if (item.IsSelected)
            {
                codes.Add(item.Pack.Code);
            }
        }

        codes.AddRange(_otherCodes);
        _settings.OcrLanguage = OcrLanguageCatalog.Format(CollectionsMarshal.AsSpan(codes));
        Downloads.Say(codes.Count == 0 ? LocalizedMessage.Get(UiText, "No language is ticked, so English is used.") : LocalizedMessage.Literal(string.Empty));
        _changed();
    }
}
