// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.ViewModels.Preferences;

/// <summary>Copies the choices of one set of preferences to another, as putting every setting back to its default does.</summary>
internal static class PreferenceValues
{
    /// <summary>Gives preferences the choices of others. What the reader typed, such as a name, a key or a server, stays as it is.</summary>
    /// <param name="to">The preferences to change.</param>
    /// <param name="from">The preferences to read.</param>
    internal static void Copy(PreferencesViewModel to, PreferencesViewModel from)
    {
        to.InterfaceLanguage = from.InterfaceLanguage;
        to.SpeechEngine = from.SpeechEngine;
        to.OpeningZoom = from.OpeningZoom;
        to.FileChange = from.FileChange;
        CopyReading(to, from);
        CopyDisplay(to, from);
        CopySharpness(to.Sharpness, from.Sharpness);
    }

    /// <summary>Copies the choices about reading and about what a document may ask for.</summary>
    /// <param name="to">The preferences to change.</param>
    /// <param name="from">The preferences to read.</param>
    private static void CopyReading(PreferencesViewModel to, PreferencesViewModel from)
    {
        to.ReopenAtLastPage = from.ReopenAtLastPage;
        to.FollowOpenAction = from.FollowOpenAction;
        to.FollowPageMode = from.FollowPageMode;
        to.FollowPageLayout = from.FollowPageLayout;
        to.FollowDisplayDocTitle = from.FollowDisplayDocTitle;
        to.FollowPrintDefaults = from.FollowPrintDefaults;
        to.IgnoreOutlineColours = from.IgnoreOutlineColours;
        to.FollowPageTransitions = from.FollowPageTransitions;
        to.FollowPageTimings = from.FollowPageTimings;
        to.CheckSpelling = from.CheckSpelling;
        to.KeepKeyboardCursor = from.KeepKeyboardCursor;
        to.ShowPreviewOnlyFonts = from.ShowPreviewOnlyFonts;
    }

    /// <summary>Copies the choices about how the window and its pages look.</summary>
    /// <param name="to">The preferences to change.</param>
    /// <param name="from">The preferences to read.</param>
    private static void CopyDisplay(PreferencesViewModel to, PreferencesViewModel from)
    {
        to.ColorScheme = from.ColorScheme;
        to.RenderBackend = from.RenderBackend;
        to.PageTone = from.PageTone;
        to.CustomPaper = from.CustomPaper;
        to.CustomInk = from.CustomInk;
        to.Toolbar = from.Toolbar;
        to.Motion = from.Motion;
        to.Caret = from.Caret;
        to.FontSize = from.FontSize;
        to.FormHighlightColor = from.FormHighlightColor;
        to.FormHighlightOpacity = from.FormHighlightOpacity;
    }

    /// <summary>Copies each sharpness choice; the named set follows them.</summary>
    /// <param name="to">The choices to change.</param>
    /// <param name="from">The choices to read.</param>
    private static void CopySharpness(SharpnessViewModel to, SharpnessViewModel from)
    {
        to.TextEdges = from.TextEdges;
        to.SmoothGraphics = from.SmoothGraphics;
        to.SmoothImages = from.SmoothImages;
        to.StrokeAdjustment = from.StrokeAdjustment;
        to.MinimumLineWidth = from.MinimumLineWidth;
        to.AreaImageReduction = from.AreaImageReduction;
        to.SmallTextMasks = from.SmallTextMasks;
        to.TextHinting = from.TextHinting;
        to.TextContrast = from.TextContrast;
    }
}
