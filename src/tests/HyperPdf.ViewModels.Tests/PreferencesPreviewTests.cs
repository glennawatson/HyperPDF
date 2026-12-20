// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Windows.Input;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Ocr;
using HyperPdf.Core.Rendering;
using HyperPdf.Core.Settings;
using HyperPdf.ViewModels.Preferences;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks that Preferences shows how choices look before they are kept, and keeps them only when they are applied.</summary>
public sealed class PreferencesPreviewTests
{
    /// <summary>The bytes in a BGRA pixel.</summary>
    private const int PixelBytes = 4;

    /// <summary>The settings file of the test services.</summary>
    private const string SettingsFile = "settings.json";

    /// <summary>The strongest form field highlight offered.</summary>
    private const int Strongest = 6;

    /// <summary>Verifies that the app looks as chosen straight away, goes back when the window is cancelled, and nothing is saved.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Cancelling_PutsTheLookBack()
    {
        using var test = new TestServices();
        var before = test.Services.CurrentTheme;
        ResolvedLook tried;
        using (var preferences = new PreferencesViewModel(test.Services) { ColorScheme = (int)ColorSchemeChoice.Dark, PageTone = (int)PageToneChoice.CalmNight })
        {
            tried = new(test.Services.CurrentTheme.Scheme.Name, test.Services.Settings.ColorScheme, preferences.HasChanges);
        }

        await Assert.That(tried.Scheme).IsNotEqualTo(before.Scheme.Name);
        await Assert.That(tried.Saved).IsEqualTo(ColorSchemeChoice.FollowDesktop);
        await Assert.That(tried.HasChanges).IsTrue();
        await Assert.That(test.Services.CurrentTheme).IsEqualTo(before);
        await Assert.That(test.Services.Settings.PageTone).IsEqualTo(default(PageToneChoice));
    }

    /// <summary>Verifies that Apply is offered only for a change, keeps it and saves it, and leaves alone what the window does not show.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Applying_KeepsTheChoices()
    {
        using var test = new TestServices();
        using var preferences = new PreferencesViewModel(test.Services);
        var apply = (ICommand)preferences.ApplyCommand;
        var first = apply.CanExecute(null);
        preferences.ColorScheme = (int)ColorSchemeChoice.Dark;
        var changed = apply.CanExecute(null);
        test.Services.Settings.MaxOpenDocuments = 1;

        _ = await preferences.ApplyCommand.Execute().ToTask();
        var saved = new SettingsStore(Path.Combine(test.Directory, SettingsFile)).Load();

        await Assert.That(first).IsFalse();
        await Assert.That(changed).IsTrue();
        await Assert.That(apply.CanExecute(null)).IsFalse();
        await Assert.That(saved.ColorScheme).IsEqualTo(ColorSchemeChoice.Dark);
        await Assert.That(saved.MaxOpenDocuments).IsEqualTo(1);
    }

    /// <summary>Verifies that the recognition languages ticked are kept with the other choices, and forgotten with them.</summary>
    /// <param name="apply">Whether the choices are applied.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task TickedLanguages_AreKeptOnlyWhenApplied(bool apply)
    {
        using var test = new TestServices();
        var german = OcrLanguageCatalog.Find("deu")!;
        using (var preferences = new PreferencesViewModel(test.Services))
        {
            preferences.OcrLanguages.Items.Single(item => item.Pack == german).IsSelected = true;
            if (apply)
            {
                _ = await preferences.AcceptCommand.Execute().ToTask();
            }
        }

        await Assert.That(OcrLanguageCatalog.Parse(test.Services.Settings.OcrLanguage).Contains(german.Code)).IsEqualTo(apply);
    }

    /// <summary>Verifies that a named set of sharpness choices sets each of them, and that changing one leaves the set.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task SharpnessSet_SetsEveryChoice()
    {
        using var test = new TestServices();
        using var preferences = new PreferencesViewModel(test.Services);
        var sharpness = preferences.Sharpness;
        var shown = preferences.Preview.Sample;

        sharpness.Preset = (int)SharpnessPreset.Crisp;
        var crisp = new SharpnessLook(sharpness.TextEdges, sharpness.SmoothGraphics, sharpness.SmoothImages);
        var stayed = preferences.Preview.Sample;
        var described = sharpness.PresetDescription;
        sharpness.SmoothImages = true;
        var left = sharpness.Preset;
        sharpness.Preset = (int)SharpnessPreset.Smooth;

        await Assert.That(crisp).IsEqualTo(new((int)TextEdgeChoice.Sharp, false, false));
        await Assert.That(stayed).IsEqualTo(shown);
        await Assert.That(described).IsNotEqualTo(sharpness.PresetDescription);
        await Assert.That(left).IsEqualTo((int)SharpnessPreset.Custom);
        await Assert.That(sharpness.SmoothGraphics).IsTrue();
        await Assert.That(sharpness.SmoothImages).IsTrue();
    }

    /// <summary>Verifies that each sharpness choice changes the sample that shows it, beside the sample as pages are drawn now, and brings that sample up.</summary>
    /// <param name="choice">The choice changed.</param>
    /// <param name="shownOn">The sample that shows it.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(nameof(SharpnessViewModel.TextEdges), nameof(SharpnessDemonstration.Text))]
    [Arguments(nameof(SharpnessViewModel.TextHinting), nameof(SharpnessDemonstration.Text))]
    [Arguments(nameof(SharpnessViewModel.TextContrast), nameof(SharpnessDemonstration.Text))]
    [Arguments(nameof(SharpnessViewModel.SmallTextMasks), nameof(SharpnessDemonstration.Text))]
    [Arguments(nameof(SharpnessViewModel.SmoothGraphics), nameof(SharpnessDemonstration.Lines))]
    [Arguments(nameof(SharpnessViewModel.StrokeAdjustment), nameof(SharpnessDemonstration.Lines))]
    [Arguments(nameof(SharpnessViewModel.MinimumLineWidth), nameof(SharpnessDemonstration.Lines))]
    [Arguments(nameof(SharpnessViewModel.SmoothImages), nameof(SharpnessDemonstration.Pictures))]
    [Arguments(nameof(SharpnessViewModel.AreaImageReduction), nameof(SharpnessDemonstration.Pictures))]
    public async Task SharpnessChoice_ShowsOnItsSample(string choice, string shownOn)
    {
        var sample = Enum.Parse<SharpnessDemonstration>(shownOn);
        using var test = new TestServices();
        using var preferences = new PreferencesViewModel(test.Services);
        var preview = preferences.Preview;
        _ = await TestWait.UntilAsync(() => !preview.Page.Pixels.IsEmpty);
        var same = SampleOf(preview, sample);

        Change(preferences.Sharpness, choice);
        _ = await TestWait.UntilAsync(() => !SampleOf(preview, sample).Now.Pixels.Equals(SampleOf(preview, sample).Chosen.Pixels));
        var compared = SampleOf(preview, sample);

        await Assert.That(same.Now.Pixels.Equals(same.Chosen.Pixels)).IsTrue();
        await Assert.That(preview.Sample).IsEqualTo((int)sample);
        await Assert.That(compared.Now.Pixels.Span.SequenceEqual(same.Now.Pixels.Span)).IsTrue();
        await Assert.That(compared.Chosen.Pixels.Span.SequenceEqual(compared.Now.Pixels.Span)).IsFalse();
    }

    /// <summary>Verifies that the sample page takes the paper and ink chosen, and marks its form field in the colour chosen.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task SamplePage_ShowsTheColours()
    {
        const uint Paper = 0xFF102040;
        const uint Field = 0xFFFF0000;
        using var test = new TestServices();
        using var preferences = new PreferencesViewModel(test.Services) { PageTone = (int)PageToneChoice.Custom, CustomPaper = Paper, CustomInk = uint.MaxValue };
        _ = await TestWait.UntilAsync(() => Corner(preferences.Preview.Page) == Paper);
        var plain = preferences.Preview.Page;

        preferences.FormHighlightColor = Field;
        preferences.FormHighlightOpacity = Strongest;
        _ = await TestWait.UntilAsync(() => !preferences.Preview.Page.Pixels.Equals(plain.Pixels));

        await Assert.That(Corner(preferences.Preview.Page)).IsEqualTo(Paper);
        await Assert.That(preferences.Preview.Page.Pixels.Span.SequenceEqual(plain.Pixels.Span)).IsFalse();
    }

    /// <summary>Verifies that a picture made bigger repeats each pixel and mixes none.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Magnify_RepeatsEachPixel()
    {
        const int Times = 2;
        byte[] left = [1, 2, 3, 4];
        byte[] right = [5, 6, 7, 8];
        byte[] row = [.. left, .. left, .. right, .. right];
        byte[] small = [.. left, .. right];

        var bigger = SettingsSample.Magnify(new(small, Times, 1), Times);

        await Assert.That(bigger.Width).IsEqualTo(Times * Times);
        await Assert.That(bigger.Height).IsEqualTo(Times);
        await Assert.That(bigger.Pixels.ToArray()).IsEquivalentTo([.. row, .. row]);
    }

    /// <summary>Reads the first pixel of a picture.</summary>
    /// <param name="picture">The picture.</param>
    /// <returns>The pixel as 0xAARRGGBB, or zero for no picture.</returns>
    private static uint Corner(in PageImageSource picture) => picture.Pixels.IsEmpty ? 0 : BitConverter.ToUInt32(picture.Pixels.Span[..PixelBytes]);

    /// <summary>Gets a sample.</summary>
    /// <param name="preview">The samples.</param>
    /// <param name="sample">Which one.</param>
    /// <returns>The two pictures.</returns>
    private static SamplePair SampleOf(SettingsPreviewViewModel preview, SharpnessDemonstration sample) => sample switch
    {
        SharpnessDemonstration.Text => preview.Text,
        SharpnessDemonstration.Lines => preview.Lines,
        _ => preview.Pictures,
    };

    /// <summary>Gives a sharpness choice another value.</summary>
    /// <param name="sharpness">The choices.</param>
    /// <param name="choice">The choice's name.</param>
    private static void Change(SharpnessViewModel sharpness, string choice)
    {
        Action change = choice switch
        {
            nameof(SharpnessViewModel.TextEdges) => () => sharpness.TextEdges = (int)TextEdgeChoice.Sharp,
            nameof(SharpnessViewModel.TextHinting) => () => sharpness.TextHinting = (int)TextHintingChoice.Full,
            nameof(SharpnessViewModel.TextContrast) => () => sharpness.TextContrast++,
            nameof(SharpnessViewModel.SmallTextMasks) => () => sharpness.SmallTextMasks = !sharpness.SmallTextMasks,
            nameof(SharpnessViewModel.SmoothGraphics) => () => sharpness.SmoothGraphics = !sharpness.SmoothGraphics,
            nameof(SharpnessViewModel.StrokeAdjustment) => () => sharpness.StrokeAdjustment = (int)StrokeAdjustmentChoice.Always,
            nameof(SharpnessViewModel.MinimumLineWidth) => () => sharpness.MinimumLineWidth = RenderSharpness.MaxMinimumLineWidth,
            nameof(SharpnessViewModel.SmoothImages) => () => sharpness.SmoothImages = !sharpness.SmoothImages,
            _ => () => sharpness.AreaImageReduction = !sharpness.AreaImageReduction,
        };
        change();
    }

    /// <summary>Some of the choices a named set makes.</summary>
    /// <param name="TextEdges">The edges of text.</param>
    /// <param name="SmoothGraphics">Whether shapes have soft edges.</param>
    /// <param name="SmoothImages">Whether pictures are smoothed.</param>
    private readonly record struct SharpnessLook(int TextEdges, bool SmoothGraphics, bool SmoothImages);

    /// <summary>What the app looked like while choices were tried.</summary>
    /// <param name="Scheme">The colour scheme on screen.</param>
    /// <param name="Saved">The colour scheme in the settings.</param>
    /// <param name="HasChanges">Whether there was something to apply.</param>
    private readonly record struct ResolvedLook(string Scheme, ColorSchemeChoice Saved, bool HasChanges);
}
