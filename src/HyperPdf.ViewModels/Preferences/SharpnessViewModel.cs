// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Rendering;
using HyperPdf.Core.Settings;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Preferences;

/// <summary>
/// The text and image sharpness choices. A named set (smooth, sharp or crisp) fills in the individual choices, and changing
/// an individual choice moves the named set to the one that matches, or to Custom. Choices are kept when the window applies them; the
/// list indexes match the explicit values of the render enums.
/// </summary>
[DebuggerDisplay("SharpnessViewModel")]
public sealed partial class SharpnessViewModel : ReactiveObject, IDisposable, ILocalisationChildren
{
    /// <summary>The services.</summary>
    private readonly AppServices _services;

    /// <summary>The settings each choice is written to.</summary>
    private readonly AppSettings _settings;

    /// <summary>Tells the window that a choice changed, and what it changes on a page.</summary>
    private readonly Action<SharpnessDemonstration>? _changed;

    /// <summary>Subscriptions writing each choice to the settings.</summary>
    private readonly MultipleDisposable _subscriptions = [];

    /// <summary>Whether the view model is setting its own values, so the change handlers leave them alone.</summary>
    private bool _syncing;

    /// <summary>Initializes a new instance of the <see cref="SharpnessViewModel"/> class.</summary>
    /// <param name="services">The application services.</param>
    /// <param name="settings">The settings the choices are read from and written to.</param>
    /// <param name="changed">Tells the window that a choice changed, or <see langword="null"/> to show the choices without writing anything back.</param>
    internal SharpnessViewModel(AppServices services, AppSettings settings, Action<SharpnessDemonstration>? changed)
    {
        _services = services;
        _settings = settings;
        _changed = changed;
        Load(settings.Sharpness);
        _presetDescriptionHelper = this.WhenChanged(static x => x.Preset).Select(SharpnessText.DescribePreset).ToProperty(this, static x => x.PresetDescription);
        _subscriptions.Add(_presetDescriptionHelper);
        if (changed is not null)
        {
            FollowChoices();
        }
    }

    /// <summary>Gets the named sets in enum order.</summary>
    public static IReadOnlyList<string> PresetOptions { get; } = UiText.CreateChoices(["Smooth", "Sharp", "Crisp", "Custom"]);

    /// <summary>Gets the text edge choices in enum order.</summary>
    public static IReadOnlyList<string> TextEdgeOptions { get; } = UiText.CreateChoices(["Smooth", "Sharp", "LCD"]);

    /// <summary>Gets the small text hinting choices in enum order.</summary>
    public static IReadOnlyList<string> TextHintingOptions { get; } = UiText.CreateChoices(["None", "Slight", "Full"]);

    /// <summary>Gets the small text contrast choices; the index is the contrast level.</summary>
    public static IReadOnlyList<string> TextContrastOptions { get; } = UiText.CreateChoices(["Normal", "Darker", "Darkest", "Boldest"]);

    /// <summary>Gets the stroke adjustment choices in enum order.</summary>
    public static IReadOnlyList<string> StrokeAdjustmentOptions { get; } = UiText.CreateChoices(["Off", "When the page asks", "Always"]);

    /// <summary>Gets the minimum line thickness choices; the index is the number of pixels.</summary>
    public static IReadOnlyList<string> MinimumLineOptions { get; } = UiText.CreateChoices(["Off", "1 pixel", "2 pixels", "3 pixels"]);

    /// <summary>Gets or sets the named set index; Custom when the individual choices match no named set.</summary>
    [Reactive]
    public partial int Preset { get; set; }

    /// <summary>Gets what the chosen named set does.</summary>
    [ObservableAsProperty]
    public partial string PresetDescription { get; }

    /// <summary>Gets or sets the text edge index.</summary>
    [Reactive]
    public partial int TextEdges { get; set; }

    /// <summary>Gets or sets a value indicating whether the edges of shapes and lines are smoothed.</summary>
    [Reactive]
    public partial bool SmoothGraphics { get; set; }

    /// <summary>Gets or sets a value indicating whether scaled images are smoothed.</summary>
    [Reactive]
    public partial bool SmoothImages { get; set; }

    /// <summary>Gets or sets the stroke adjustment index.</summary>
    [Reactive]
    public partial int StrokeAdjustment { get; set; }

    /// <summary>Gets or sets the minimum line thickness index, which is also the number of pixels.</summary>
    [Reactive]
    public partial int MinimumLineWidth { get; set; }

    /// <summary>Gets or sets a value indicating whether big image reductions average the pixels they cover.</summary>
    [Reactive]
    public partial bool AreaImageReduction { get; set; }

    /// <summary>Gets or sets a value indicating whether small text is drawn from remembered glyph shapes.</summary>
    [Reactive]
    public partial bool SmallTextMasks { get; set; }

    /// <summary>Gets or sets the small text hinting index.</summary>
    [Reactive]
    public partial int TextHinting { get; set; }

    /// <summary>Gets or sets the small text contrast index, which is also the contrast level.</summary>
    [Reactive]
    public partial int TextContrast { get; set; }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _subscriptions.Dispose();

    /// <inheritdoc/>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    void ILocalisationChildren.Refresh(HashSet<object> visited) => LocalisationRefresh.RefreshCore(_services, visited);

    /// <summary>Shows the choices the settings now hold, as after every setting is put back to its default.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Reload() => Load(_settings.Sharpness);

    /// <summary>Loads each choice.</summary>
    /// <param name="sharpness">The choices to show.</param>
    private void Load(RenderSharpness sharpness)
    {
        _syncing = true;
        try
        {
            Show(sharpness);
        }
        finally
        {
            _syncing = false;
        }
    }

    /// <summary>Shows saved choices in the individual choices and the named set. The caller holds <see cref="_syncing"/>.</summary>
    /// <param name="sharpness">The choices.</param>
    private void Show(RenderSharpness sharpness)
    {
        Preset = (int)SharpnessPresets.Match(sharpness);
        TextEdges = (int)sharpness.TextEdges;
        SmoothGraphics = sharpness.SmoothGraphics;
        SmoothImages = sharpness.SmoothImages;
        StrokeAdjustment = (int)sharpness.StrokeAdjustment;
        MinimumLineWidth = sharpness.MinimumLineWidth;
        AreaImageReduction = sharpness.AreaImageReduction;
        SmallTextMasks = sharpness.SmallTextMasks;
        TextHinting = (int)sharpness.TextHinting;
        TextContrast = sharpness.TextDarkness;
    }

    /// <summary>Writes each later change of a choice to the settings.</summary>
    private void FollowChoices()
    {
        _subscriptions.Add(this.WhenChanged(static x => x.Preset).Skip(1).SubscribeSafe(ApplyPreset, ErrorTrace.Write));
        TakeText();
        TakeLines();
        TakePictures();
    }

    /// <summary>Writes later changes of the choices that change text to the settings.</summary>
    private void TakeText()
    {
        Follow(SharpnessDemonstration.Text, this.WhenChanged(static x => x.TextEdges), static (s, index) => s with { TextEdges = (TextEdgeChoice)index });
        Follow(SharpnessDemonstration.Text, this.WhenChanged(static x => x.SmallTextMasks), static (s, on) => s with { SmallTextMasks = on });
        Follow(SharpnessDemonstration.Text, this.WhenChanged(static x => x.TextHinting), static (s, index) => s with { TextHinting = (TextHintingChoice)index });
        Follow(SharpnessDemonstration.Text, this.WhenChanged(static x => x.TextContrast), static (s, level) => s with { TextDarkness = level });
    }

    /// <summary>Writes later changes of the choices that change lines and shapes to the settings.</summary>
    private void TakeLines()
    {
        Follow(SharpnessDemonstration.Lines, this.WhenChanged(static x => x.SmoothGraphics), static (s, on) => s with { SmoothGraphics = on });
        Follow(SharpnessDemonstration.Lines, this.WhenChanged(static x => x.StrokeAdjustment), static (s, index) => s with { StrokeAdjustment = (StrokeAdjustmentChoice)index });
        Follow(SharpnessDemonstration.Lines, this.WhenChanged(static x => x.MinimumLineWidth), static (s, pixels) => s with { MinimumLineWidth = pixels });
    }

    /// <summary>Writes later changes of the choices that change pictures to the settings.</summary>
    private void TakePictures()
    {
        Follow(SharpnessDemonstration.Pictures, this.WhenChanged(static x => x.SmoothImages), static (s, on) => s with { SmoothImages = on });
        Follow(SharpnessDemonstration.Pictures, this.WhenChanged(static x => x.AreaImageReduction), static (s, on) => s with { AreaImageReduction = on });
    }

    /// <summary>Writes each later value of a choice to the settings, and has the demonstration of it shown.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="demonstration">What the choice changes on a page.</param>
    /// <param name="source">The choice's changes; the first value is the loaded one and is skipped.</param>
    /// <param name="change">Gives the choices with the value applied.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Follow<T>(SharpnessDemonstration demonstration, IObservable<T> source, Func<RenderSharpness, T, RenderSharpness> change) =>
        _subscriptions.Add(
        source.Skip(1).SubscribeSafe(
                value =>
{
    if (_syncing)
    {
        return;
    }

    // The setter brings the value into range, so an out of range index still gives a working choice.
    _settings.Sharpness = change(_settings.Sharpness, value);
    SelectMatchingPreset();
    _changed?.Invoke(demonstration);
        },
            ErrorTrace.Write));

    /// <summary>Moves the named set to the one that matches the individual choices, or to Custom.</summary>
    private void SelectMatchingPreset()
    {
        _syncing = true;
        try
        {
            Preset = (int)SharpnessPresets.Match(_settings.Sharpness);
        }
        finally
        {
            _syncing = false;
        }
    }

    /// <summary>Applies a named set when the person picks one: every individual choice takes the set's value.</summary>
    /// <param name="index">The picked set index.</param>
    private void ApplyPreset(int index)
    {
        if (_syncing || SharpnessPresets.Get((SharpnessPreset)index) is not { } choices)
        {
            return;
        }

        _settings.Sharpness = choices;
        _syncing = true;
        try
        {
            Show(_settings.Sharpness);
        }
        finally
        {
            _syncing = false;
        }

        // A named set changes everything, so the demonstration shown stays the one the person is looking at.
        _changed?.Invoke(SharpnessDemonstration.Any);
    }
}
