// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Settings;
using HyperPdf.ViewModels;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks the custom page colours and the always-on keyboard cursor in Preferences.</summary>
public sealed class DocumentColourPreferencesTests
{
    /// <summary>The settings file name.</summary>
    private const string SettingsFile = "settings.json";

    /// <summary>A custom paper colour, as it is saved.</summary>
    private const uint NavyPaper = 0x102040U;

    /// <summary>A custom ink colour, as it is saved.</summary>
    private const uint CreamInk = 0xFFF0C0U;

    /// <summary>What makes a saved colour solid, as the colour picker shows it.</summary>
    private const uint Solid = 0xFF000000U;

    /// <summary>A grey paper colour.</summary>
    private const uint GreyPaper = 0xFF808080U;

    /// <summary>An ink colour too close to the grey paper to read.</summary>
    private const uint GreyInk = 0xFF909090U;

    /// <summary>Choosing custom colours shows their pickers, says how well they read and saves them when they are applied.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task CustomColours_AreSavedWhenApplied()
    {
        using var test = new TestServices();
        using var preferences = new PreferencesViewModel(test.Services);

        await Assert.That(preferences.UsesCustomPageTone).IsFalse();
        preferences.PageTone = (int)PageToneChoice.Custom;
        preferences.CustomPaper = Solid | NavyPaper;
        preferences.CustomInk = Solid | CreamInk;
        var before = test.Services.Settings.CustomPaperColor;
        _ = await preferences.ApplyCommand.Execute().ToTask();

        await Assert.That(preferences.UsesCustomPageTone).IsTrue();
        await Assert.That(before).IsEqualTo(0U);
        await Assert.That(test.Services.Settings.CustomInkColor).IsEqualTo(CreamInk);
        await Assert.That(preferences.CustomToneContrast).StartsWith("Contrast ");
        var saved = new SettingsStore(Path.Combine(test.Directory, SettingsFile)).Load();
        await Assert.That(saved.PageTone).IsEqualTo(PageToneChoice.Custom);
        await Assert.That(saved.CustomPaperColor).IsEqualTo(NavyPaper);
    }

    /// <summary>A pair that is hard to read says so.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task LowContrastIsReported()
    {
        using var test = new TestServices();
        using var preferences = new PreferencesViewModel(test.Services) { CustomPaper = GreyPaper, CustomInk = GreyInk };

        await Assert.That(preferences.CustomToneContrast).Contains("hard to read");
    }

    /// <summary>With the keyboard cursor kept, a document opens in caret browsing.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task KeptKeyboardCursorOpensDocumentsInCaretMode()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("before.pdf", 1)]);
        await Assert.That(main.SelectedTab!.IsCaretMode).IsFalse();

        using var preferences = new PreferencesViewModel(test.Services) { KeepKeyboardCursor = true };
        _ = await preferences.AcceptCommand.Execute().ToTask();
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("after.pdf", 1)]);

        await Assert.That(test.Services.Settings.KeepKeyboardCursor).IsTrue();
        await Assert.That(main.SelectedTab!.IsCaretMode).IsTrue();
    }
}
