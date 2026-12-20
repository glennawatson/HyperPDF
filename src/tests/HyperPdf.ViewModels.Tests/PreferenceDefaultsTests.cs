// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Windows.Input;
using HyperPdf.Core.Settings;
using HyperPdf.ViewModels.Preferences;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Puts every setting back to its default, then brings the reader's own settings back.</summary>
public sealed class PreferenceDefaultsTests
{
    /// <summary>A name the reader typed.</summary>
    private const string Author = "A Reader";

    /// <summary>A paper colour.</summary>
    private const uint Paper = 0xFF123456U;

    /// <summary>An ink colour.</summary>
    private const uint Ink = 0xFF654321U;

    /// <summary>Verifies that the defaults replace every choice, keep what was typed, and are kept only once they are applied.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ResetAll_PutsEveryChoiceBack_OnceApplied()
    {
        using var services = new TestServices();
        using var preferences = new PreferencesViewModel(services.Services) { CommentAuthor = Author };
        var normal = Choices(preferences);
        ChangeEvery(preferences);
        var changed = Choices(preferences);
        _ = await preferences.ApplyCommand.Execute().ToTask();
        var used = services.Services.Settings.Motion;

        ((ICommand)preferences.ResetAllCommand).Execute(null);
        var waiting = services.Services.Settings.Motion;
        _ = await preferences.ApplyCommand.Execute().ToTask();
        using var again = new PreferencesViewModel(services.Services);

        await Assert.That(changed.Where((value, i) => value == normal[i])).IsEmpty();
        await Assert.That(Choices(preferences)).IsEquivalentTo(normal);
        await Assert.That(Choices(again)).IsEquivalentTo(normal);
        await Assert.That(waiting).IsEqualTo(used);
        await Assert.That(services.Services.Settings.Motion).IsNotEqualTo(used);
        await Assert.That(preferences.CommentAuthor).IsEqualTo(Author);
        await Assert.That(services.Services.Settings.CommentAuthor).IsEqualTo(Author);
    }

    /// <summary>Gives every choice another value.</summary>
    /// <param name="preferences">The preferences.</param>
    private static void ChangeEvery(PreferencesViewModel preferences)
    {
        preferences.InterfaceLanguage++;
        preferences.SpeechEngine++;
        preferences.OpeningZoom = Other(preferences.OpeningZoom);
        preferences.FileChange = Other(preferences.FileChange);
        preferences.ReopenAtLastPage = !preferences.ReopenAtLastPage;
        preferences.FollowOpenAction = !preferences.FollowOpenAction;
        preferences.FollowPageMode = !preferences.FollowPageMode;
        preferences.FollowPageLayout = !preferences.FollowPageLayout;
        preferences.FollowDisplayDocTitle = !preferences.FollowDisplayDocTitle;
        preferences.FollowPrintDefaults = !preferences.FollowPrintDefaults;
        preferences.IgnoreOutlineColours = !preferences.IgnoreOutlineColours;
        preferences.FollowPageTransitions = !preferences.FollowPageTransitions;
        preferences.FollowPageTimings = !preferences.FollowPageTimings;
        preferences.CheckSpelling = !preferences.CheckSpelling;
        preferences.KeepKeyboardCursor = !preferences.KeepKeyboardCursor;
        preferences.ShowPreviewOnlyFonts = !preferences.ShowPreviewOnlyFonts;
        preferences.ColorScheme = Other(preferences.ColorScheme);
        preferences.PageTone = Other(preferences.PageTone);
        preferences.CustomPaper = Paper;
        preferences.CustomInk = Ink;
        preferences.Toolbar = Other(preferences.Toolbar);
        preferences.Motion = Other(preferences.Motion);
        preferences.Caret = Other(preferences.Caret);
        preferences.FontSize = Other(preferences.FontSize);
        preferences.FormHighlightColor = Paper;
        preferences.FormHighlightOpacity = Other(preferences.FormHighlightOpacity);
        preferences.Sharpness.TextEdges = Other(preferences.Sharpness.TextEdges);
        preferences.Sharpness.SmoothGraphics = !preferences.Sharpness.SmoothGraphics;
        preferences.Sharpness.SmoothImages = !preferences.Sharpness.SmoothImages;
        preferences.Sharpness.StrokeAdjustment = Other(preferences.Sharpness.StrokeAdjustment);
        preferences.Sharpness.MinimumLineWidth = Other(preferences.Sharpness.MinimumLineWidth);
        preferences.Sharpness.AreaImageReduction = !preferences.Sharpness.AreaImageReduction;
        preferences.Sharpness.SmallTextMasks = !preferences.Sharpness.SmallTextMasks;
        preferences.Sharpness.TextHinting = Other(preferences.Sharpness.TextHinting);
        preferences.Sharpness.TextContrast = Other(preferences.Sharpness.TextContrast);
    }

    /// <summary>Gets another place in a list.</summary>
    /// <param name="index">The place.</param>
    /// <returns>The first place, or the second for the first.</returns>
    private static int Other(int index) => index == 0 ? 1 : 0;

    /// <summary>Reads every choice, each with its name so two lists can be compared.</summary>
    /// <param name="preferences">The preferences.</param>
    /// <returns>The choices.</returns>
    private static string[] Choices(PreferencesViewModel preferences) =>
    [
        $"language {preferences.InterfaceLanguage}",
        $"speech {preferences.SpeechEngine}",
        $"zoom {preferences.OpeningZoom}",
        $"file change {preferences.FileChange}",
        $"reopen {preferences.ReopenAtLastPage}",
        $"open action {preferences.FollowOpenAction}",
        $"page mode {preferences.FollowPageMode}",
        $"page layout {preferences.FollowPageLayout}",
        $"title {preferences.FollowDisplayDocTitle}",
        $"print {preferences.FollowPrintDefaults}",
        $"outline {preferences.IgnoreOutlineColours}",
        $"transitions {preferences.FollowPageTransitions}",
        $"timings {preferences.FollowPageTimings}",
        $"spelling {preferences.CheckSpelling}",
        $"cursor {preferences.KeepKeyboardCursor}",
        $"fonts {preferences.ShowPreviewOnlyFonts}",
        $"scheme {preferences.ColorScheme}",
        $"tone {preferences.PageTone}",
        $"paper {preferences.CustomPaper}",
        $"ink {preferences.CustomInk}",
        $"tool bar {preferences.Toolbar}",
        $"motion {preferences.Motion}",
        $"caret {preferences.Caret}",
        $"text size {preferences.FontSize}",
        $"form colour {preferences.FormHighlightColor}",
        $"form strength {preferences.FormHighlightOpacity}",
        $"edges {preferences.Sharpness.TextEdges}",
        $"smooth graphics {preferences.Sharpness.SmoothGraphics}",
        $"smooth images {preferences.Sharpness.SmoothImages}",
        $"strokes {preferences.Sharpness.StrokeAdjustment}",
        $"lines {preferences.Sharpness.MinimumLineWidth}",
        $"averaging {preferences.Sharpness.AreaImageReduction}",
        $"masks {preferences.Sharpness.SmallTextMasks}",
        $"hinting {preferences.Sharpness.TextHinting}",
        $"contrast {preferences.Sharpness.TextContrast}",
    ];
}
