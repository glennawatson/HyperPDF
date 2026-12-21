// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Text.Json.Serialization;
using HyperPdf.Core.Layout;
using HyperPdf.Core.Rendering;

namespace HyperPdf.Core.Settings;

/// <summary>User preferences persisted between runs.</summary>
[DebuggerDisplay("AppSettings: {ColorScheme}, {PageTone}, cache {TileCacheMegabytes} MB")]
public sealed class AppSettings
{
    /// <summary>The paper colour a custom page colour starts with: black.</summary>
    internal const uint DefaultCustomPaper = 0x000000U;

    /// <summary>The ink colour a custom page colour starts with: yellow.</summary>
    internal const uint DefaultCustomInk = 0xFFFF00U;

    /// <summary>Gets or sets the interface culture name; empty follows the desktop on the next launch.</summary>
    public string InterfaceLanguage { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether the first-launch language dialog has been answered.</summary>
    public bool InterfaceLanguageAsked { get; set; }

    /// <summary>Gets or sets the colour scheme.</summary>
    public ColorSchemeChoice ColorScheme { get; set; }

    /// <summary>Gets or sets how pages are coloured.</summary>
    public PageToneChoice PageTone { get; set; }

    /// <summary>Gets or sets the paper colour as 0xRRGGBB, used when <see cref="PageTone"/> is <see cref="PageToneChoice.Custom"/>.</summary>
    public uint CustomPaperColor { get; set; } = DefaultCustomPaper;

    /// <summary>Gets or sets the ink colour as 0xRRGGBB, used when <see cref="PageTone"/> is <see cref="PageToneChoice.Custom"/>.</summary>
    public uint CustomInkColor { get; set; } = DefaultCustomInk;

    /// <summary>Gets or sets a value indicating whether the page tone is applied (Ctrl+I toggles it off for true colours).</summary>
    public bool PageToneEnabled { get; set; } = true;

    /// <summary>Gets or sets how tool bar buttons are labelled.</summary>
    public ToolbarStyle ToolbarStyle { get; set; }

    /// <summary>Gets or sets which way the window draws. It is read when the window opens, so a change takes effect the next time the viewer starts.</summary>
    public RenderBackendSetting RenderBackend { get; set; }

    /// <summary>Gets or sets what happens when an open file changes on disk.</summary>
    public FileChangeAction FileChangeAction { get; set; }

    /// <summary>Gets or sets whether interface transitions play.</summary>
    public MotionPreference Motion { get; set; }

    /// <summary>Gets or sets whether the text cursor blinks.</summary>
    public CaretPreference Caret { get; set; }

    /// <summary>Gets or sets the interface font size in points, or <see langword="null"/> to follow the desktop.</summary>
    public double? InterfaceFontSizePoints { get; set; }

    /// <summary>Gets or sets the name recorded as the author of new comments, or empty to use the computer's user name.</summary>
    public string CommentAuthor { get; set; } = string.Empty;

    /// <summary>
    /// Gets the signing certificates the user chose to remember, most recently used first. Only the file and who it
    /// names are kept; passwords and private keys are never saved.
    /// </summary>
    [JsonObjectCreationHandling(JsonObjectCreationHandling.Populate)]
    public List<RememberedCertificate> RememberedCertificates { get; } = [];

    /// <summary>Gets or sets the Tesseract languages used to recognise text, for example <c>eng</c> or <c>eng+deu</c>.</summary>
    public string OcrLanguage { get; set; } = "eng";

    /// <summary>Gets or sets the colour of the tint over fillable form fields, as 0xRRGGBB.</summary>
    public uint FormHighlightColor { get; set; } = HyperPdf.Core.Forms.FormHighlight.Default.Color;

    /// <summary>Gets or sets the opacity of the tint over fillable form fields, 0 (off) to 255.</summary>
    public int FormHighlightAlpha { get; set; } = HyperPdf.Core.Forms.FormHighlight.Default.Alpha;

    /// <summary>
    /// Gets or sets how sharp pages draw: text edges, thin lines and scaled images. A value read from a file is
    /// brought into range, and a missing value gives the defaults.
    /// </summary>
    public RenderSharpness Sharpness
    {
        get;
        set => field = value?.Normalize() ?? RenderSharpness.Default;
    } = RenderSharpness.Default;

    /// <summary>Gets or sets which voice reads documents aloud.</summary>
    public SpeechEngineChoice SpeechEngine { get; set; }

    /// <summary>Gets or sets the voice used to read aloud, or empty for the engine's first voice.</summary>
    public string SpeechVoice { get; set; } = string.Empty;

    /// <summary>Gets or sets how fast documents are read aloud, 1 for normal.</summary>
    public double SpeechSpeed { get; set; } = 1;

    /// <summary>Gets or sets the person's Azure Speech key. The settings file is readable only by its owner.</summary>
    public string AzureSpeechKey { get; set; } = string.Empty;

    /// <summary>Gets or sets the person's Azure Speech region, for example <c>uksouth</c>.</summary>
    public string AzureSpeechRegion { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the RFC 3161 timestamp server used when signing with a certificate, for example
    /// <c>http://timestamp.digicert.com</c>; empty signs without a trusted timestamp.
    /// </summary>
    public string TimestampServer { get; set; } = string.Empty;

    /// <summary>Gets or sets how much of the text being read aloud is marked.</summary>
    public ReadAloudHighlight ReadAloudHighlight { get; set; }

    /// <summary>Gets or sets a value indicating whether text away from what is being read is dimmed.</summary>
    public bool FocusBand { get; set; }

    /// <summary>Gets or sets Focus Mode's text size in points.</summary>
    public double FocusFontSize { get; set; } = 17;

    /// <summary>Gets or sets Focus Mode's line spacing, as a multiple of the text size.</summary>
    public double FocusLineSpacing { get; set; } = 1.6;

    /// <summary>Gets or sets Focus Mode's space between paragraphs, as a multiple of the text size.</summary>
    public double FocusParagraphSpacing { get; set; } = 1;

    /// <summary>Gets or sets Focus Mode's text column width, in characters.</summary>
    public int FocusTextWidth { get; set; } = 66;

    /// <summary>Gets or sets Focus Mode's page colour.</summary>
    public FocusPageColour FocusPageColour { get; set; }

    /// <summary>Gets or sets Focus Mode's typeface.</summary>
    public FocusFont FocusFont { get; set; }

    /// <summary>Gets where reading aloud last stopped in each document, by file path.</summary>
    [JsonObjectCreationHandling(JsonObjectCreationHandling.Populate)]
    public Dictionary<string, ReadingPosition> ReadingPositions { get; } = [];

    /// <summary>Gets or sets a value indicating whether the sidebar is shown.</summary>
    public bool ShowSidebar { get; set; } = true;

    /// <summary>Gets or sets the width of the sidebar in units of the display scale, or <see langword="null"/> until the reader moves its divider.</summary>
    public double? SidebarWidth { get; set; }

    /// <summary>Gets or sets the zoom mode for newly opened documents.</summary>
    public ZoomMode DefaultZoomMode { get; set; } = ZoomMode.FitPage;

    /// <summary>Gets or sets the page arrangement for newly opened documents.</summary>
    public PageLayoutMode DefaultLayoutMode { get; set; } = PageLayoutMode.Single;

    /// <summary>Gets or sets the rendered tile cache budget in megabytes.</summary>
    public int TileCacheMegabytes { get; set; } = 256;

    /// <summary>Gets or sets how many documents stay open in memory; others are reopened when their tab is selected.</summary>
    public int MaxOpenDocuments { get; set; } = 16;

    /// <summary>Gets or sets a value indicating whether tabs are restored on start.</summary>
    public bool RestoreSession { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether documents open with the keyboard text cursor already on the page (caret browsing).</summary>
    public bool KeepKeyboardCursor { get; set; }

    /// <summary>Gets or sets a value indicating whether words typed into form fields are checked for spelling.</summary>
    public bool CheckSpelling { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether fonts that cannot be saved in a PDF, by their licence or outlines, are
    /// offered for text. Text in them shows on screen in that font and is saved in the closest built in font.
    /// </summary>
    public bool ShowPreviewOnlyFonts { get; set; }

    /// <summary>Gets the words the reader chose to keep, which are never marked as misspelled.</summary>
    [JsonObjectCreationHandling(JsonObjectCreationHandling.Populate)]
    public List<string> IgnoredWords { get; } = [];

    /// <summary>Gets or sets a value indicating whether a document reopens at the page it was closed at.</summary>
    public bool ReopenAtLastPage { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether a document's own opening page (its <c>/OpenAction</c>) is followed. A page restored from the last visit always wins.</summary>
    public bool FollowOpenAction { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether the side panel a document asks for (its <c>/PageMode</c>) is shown.</summary>
    public bool FollowPageMode { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether the page arrangement and reading direction a document asks for are used.</summary>
    public bool FollowPageLayout { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether the window shows a document's own title when it asks for that.</summary>
    public bool FollowDisplayDocTitle { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether the print scaling, copies and two-sided choice a document asks for are the print defaults.</summary>
    public bool FollowPrintDefaults { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether the colours a document gives its bookmarks are ignored, so every bookmark has the theme's text colour.</summary>
    public bool IgnoreOutlineColours { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether presenting shows the page transitions a document asks for. Off by default, so
    /// nothing moves unless asked for; reduced motion also turns it off.
    /// </summary>
    public bool FollowPageTransitions { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether presenting moves on after the time a page asks for. Off by default, so no page
    /// changes by itself unless asked for; reduced motion also turns it off.
    /// </summary>
    public bool FollowPageTimings { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the list of pages in the side panel scrolls to keep the page being read in view.
    /// It moves only when the reader reaches the edge of the list, one page at a time, so the list does not jump about.
    /// </summary>
    public bool SidebarFollowsPage { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether the viewer asks GitHub, once at start and then once a day, whether a newer release is
    /// out. Only the list of releases is fetched; nothing about the reader or their documents is sent.
    /// </summary>
    public bool CheckForUpdates { get; set; } = true;

    /// <summary>Gets or sets the release the reader chose to skip, so it is no longer offered; empty offers every newer release.</summary>
    public string SkippedUpdateVersion { get; set; } = string.Empty;

    /// <summary>Gets or sets the release whose banner the reader closed, so the banner shows once for each release; the tool bar button stays.</summary>
    public string ClosedUpdateBannerVersion { get; set; } = string.Empty;

    /// <summary>Gets the page each recent document was closed at, newest last.</summary>
    [JsonObjectCreationHandling(JsonObjectCreationHandling.Populate)]
    public List<LastViewedPage> LastPages { get; } = [];

    /// <summary>Gets or sets the window width.</summary>
    public double WindowWidth { get; set; } = 1200;

    /// <summary>Gets or sets the window height.</summary>
    public double WindowHeight { get; set; } = 850;

    /// <summary>Gets or sets a value indicating whether the window is maximised.</summary>
    public bool WindowMaximized { get; set; }

    /// <summary>Gets the tabs open at exit.</summary>
    [JsonObjectCreationHandling(JsonObjectCreationHandling.Populate)]
    public List<SessionTab> Session { get; } = [];
}
