// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Settings;

namespace HyperPdf.ViewModels.Preferences;

/// <summary>
/// Copies the settings the Preferences window changes between the ones in use and the ones being tried. Settings the window does not show,
/// such as the open tabs and the window size, are never copied, so applying cannot undo what changed while the window was open.
/// </summary>
internal static class PreferenceSettings
{
    /// <summary>Makes settings to try choices in, starting as the ones given.</summary>
    /// <param name="from">The settings in use.</param>
    /// <returns>The settings to try choices in.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static AppSettings Draft(AppSettings from)
    {
        var draft = new AppSettings();
        Copy(draft, from);
        return draft;
    }

    /// <summary>Gives every choice its value from a new install. What the reader typed, such as a name, a key or a server, and the languages they ticked stay as they are.</summary>
    /// <param name="settings">The settings to change.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Reset(AppSettings settings) =>
        Copy(
            settings,
            new()
            {
                InterfaceLanguageAsked = settings.InterfaceLanguageAsked,
                CommentAuthor = settings.CommentAuthor,
                TimestampServer = settings.TimestampServer,
                OcrLanguage = settings.OcrLanguage,
                AzureSpeechKey = settings.AzureSpeechKey,
                AzureSpeechRegion = settings.AzureSpeechRegion,
            });

    /// <summary>Copies every setting the Preferences window changes.</summary>
    /// <param name="to">The settings to change.</param>
    /// <param name="from">The settings to read.</param>
    internal static void Copy(AppSettings to, AppSettings from)
    {
        to.InterfaceLanguage = from.InterfaceLanguage;
        to.InterfaceLanguageAsked = from.InterfaceLanguageAsked;
        to.DefaultZoomMode = from.DefaultZoomMode;
        to.FileChangeAction = from.FileChangeAction;
        to.CommentAuthor = from.CommentAuthor;
        to.TimestampServer = from.TimestampServer;
        to.OcrLanguage = from.OcrLanguage;
        to.CheckForUpdates = from.CheckForUpdates;
        CopyReading(to, from);
        CopyLook(to, from);
        CopySpeech(to, from);
    }

    /// <summary>Copies the choices about reading and about what a document may ask for.</summary>
    /// <param name="to">The settings to change.</param>
    /// <param name="from">The settings to read.</param>
    private static void CopyReading(AppSettings to, AppSettings from)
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
    /// <param name="to">The settings to change.</param>
    /// <param name="from">The settings to read.</param>
    private static void CopyLook(AppSettings to, AppSettings from)
    {
        to.ColorScheme = from.ColorScheme;
        to.RenderBackend = from.RenderBackend;
        to.PageTone = from.PageTone;
        to.PageToneEnabled = from.PageToneEnabled;
        to.CustomPaperColor = from.CustomPaperColor;
        to.CustomInkColor = from.CustomInkColor;
        to.ToolbarStyle = from.ToolbarStyle;
        to.Motion = from.Motion;
        to.Caret = from.Caret;
        to.InterfaceFontSizePoints = from.InterfaceFontSizePoints;
        to.FormHighlightColor = from.FormHighlightColor;
        to.FormHighlightAlpha = from.FormHighlightAlpha;
        to.Sharpness = from.Sharpness;
    }

    /// <summary>Copies the choice of voice service and its key.</summary>
    /// <param name="to">The settings to change.</param>
    /// <param name="from">The settings to read.</param>
    private static void CopySpeech(AppSettings to, AppSettings from)
    {
        to.SpeechEngine = from.SpeechEngine;
        to.AzureSpeechKey = from.AzureSpeechKey;
        to.AzureSpeechRegion = from.AzureSpeechRegion;
    }
}
