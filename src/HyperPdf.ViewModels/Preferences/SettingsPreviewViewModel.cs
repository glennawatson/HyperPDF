// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Settings;
using HyperPdf.Engine;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.Primitives.Signals;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Preferences;

/// <summary>
/// Sample pages drawn with the choices being tried in Preferences, by the same engine that draws documents. They are drawn away from the
/// window's thread, and only the newest choices are drawn when several change quickly.
/// </summary>
[DebuggerDisplay("SettingsPreviewViewModel: sample {Sample}")]
public sealed partial class SettingsPreviewViewModel : ReactiveObject, IDisposable
{
    /// <summary>The application services.</summary>
    private readonly AppServices _services;

    /// <summary>The looks to draw.</summary>
    private readonly Signal<SettingsLook> _looks = new();

    /// <summary>The drawing and the sample document, released in that order.</summary>
    private readonly MultipleDisposable _subscriptions = [];

    /// <summary>Initializes a new instance of the <see cref="SettingsPreviewViewModel"/> class.</summary>
    /// <param name="services">The application services.</param>
    internal SettingsPreviewViewModel(AppServices services)
    {
        _services = services;
        var sample = new SettingsSample(HyperPdfEngine.WithFontCatalog(new(() => services.FontCatalog)));
        _subscriptions.Add(
            _looks.DistinctUntilChanged()
                .SwitchMap(look => Signal.FromAsync(token => Task.FromResult(sample.Draw(look, token))).SubscribeOn(TaskPoolSequencer.Default))
                .KeepNotNull().ObserveOn(RxSchedulers.MainThreadScheduler).SubscribeSafe(Show, ErrorTrace.Write));
        _subscriptions.Add(sample);
    }

    /// <summary>Gets or sets the sharpness sample on screen: text, lines or pictures.</summary>
    [Reactive]
    public partial int Sample { get; set; }

    /// <summary>Gets letters of several sizes.</summary>
    [Reactive]
    public partial SamplePair Text { get; private set; }

    /// <summary>Gets thin lines, curves and shapes.</summary>
    [Reactive]
    public partial SamplePair Lines { get; private set; }

    /// <summary>Gets a picture made smaller and one made bigger.</summary>
    [Reactive]
    public partial SamplePair Pictures { get; private set; }

    /// <summary>Gets a page with text and a form field, in the chosen paper and ink.</summary>
    [Reactive]
    public partial PageImageSource Page { get; private set; }

    /// <inheritdoc/>
    public void Dispose()
    {
        _subscriptions.Dispose();
        _looks.Dispose();
    }

    /// <summary>Draws the samples again when what they depend on has changed.</summary>
    /// <param name="now">The settings in use.</param>
    /// <param name="tried">The settings being tried.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Show(AppSettings now, AppSettings tried) =>
        _looks.OnNext(new(now.Sharpness, tried.Sharpness, SavedColours.ReadHighlight(tried), _services.CurrentTheme.PageTone));

    /// <summary>Brings up the sample that shows what a choice changes.</summary>
    /// <param name="demonstration">The sample, or any to leave the one on screen.</param>
    internal void Bring(SharpnessDemonstration demonstration)
    {
        if (demonstration != SharpnessDemonstration.Any)
        {
            Sample = (int)demonstration;
        }
    }

    /// <summary>Shows the pictures drawn.</summary>
    /// <param name="pictures">The pictures.</param>
    private void Show(SettingsPictures pictures)
    {
        Text = pictures.Text;
        Lines = pictures.Lines;
        Pictures = pictures.Pictures;
        Page = pictures.Page;
    }
}
