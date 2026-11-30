// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Layout;
using HyperPdf.Core.Settings;
using HyperPdf.Core.Theming;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Preferences;

/// <summary>
/// The comfort settings (docs/COMFORT.md, rule 12). Each choice applies at once and is saved; the list indexes match the
/// explicit values of the settings enums.
/// </summary>
[DebuggerDisplay("PreferencesViewModel: Preferences")]
public sealed partial class PreferencesViewModel : ReactiveObject, IDisposable, ILocalisationChildren
{
    /// <summary>The resource key for the desktop preference.</summary>
    private const string FollowDesktopKey = "Follow the desktop";

    /// <summary>The contrast ratio the comfort rules ask of text.</summary>
    private const double ReadableContrast = 7;

    /// <summary>The bits in a colour channel.</summary>
    private const int ChannelBits = 8;

    /// <summary>The bits in a 0xRRGGBB colour.</summary>
    private const int ColorBits = 24;

    /// <summary>The mask of one colour channel.</summary>
    private const uint ChannelMask = 0xFF;

    /// <summary>The culture names in the order offered by the interface language selector.</summary>
    private static readonly string[] InterfaceLanguageCodes = [string.Empty, "en", "fr", "de", "zh-Hans", "ar", "es", "pt"];

    /// <summary>The interface text sizes offered, in points; index 0 follows the desktop.</summary>
    private static readonly double[] FontSizes = [0, 9, 10, 11, 12, 14, 16];

    /// <summary>The form field tint colours offered as 0xRRGGBB, in the order of <see cref="FormHighlightColorOptions"/>; the first is the default.</summary>
    private static readonly uint[] HighlightColors = [0x7FB2E5U, 0xEBDC96U, 0xB4DCB4U, 0xE6B4C8U, 0xCDB9E6U, 0xC8C8C8U];

    /// <summary>The form field tint opacities offered, 0 to 255, in the order of <see cref="FormHighlightOpacityOptions"/>.</summary>
    private static readonly int[] HighlightOpacities = [0, 26, 51, 64, 102, 153, 204];

    /// <summary>The engines in the order they are offered: MeloTTS first, as the default.</summary>
    private static readonly SpeechEngineChoice[] SpeechEngineChoices = [SpeechEngineChoice.OnDevice, SpeechEngineChoice.Kokoro, SpeechEngineChoice.Azure];

    /// <summary>The services.</summary>
    private readonly AppServices _services;

    /// <summary>Subscriptions writing each choice to the settings.</summary>
    private readonly MultipleDisposable _subscriptions = [];

    /// <summary>The choices of a new install, made the first time they are asked for.</summary>
    private PreferencesViewModel? _defaults;

    /// <summary>Initializes a new instance of the <see cref="PreferencesViewModel"/> class.</summary>
    /// <param name="services">The application services.</param>
    public PreferencesViewModel(AppServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        _services = services;
        OcrLanguages = new(services);
        _subscriptions.Add(OcrLanguages);
        Sharpness = new(services);
        _subscriptions.Add(Sharpness);
        Load(services.Settings);
        Follow();
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="PreferencesViewModel"/> class that shows settings without following them:
    /// it reads each choice once and writes nothing back. It is how the choices of a new install are read.
    /// </summary>
    /// <param name="live">The preferences whose services and recognition languages it shares.</param>
    /// <param name="shown">The settings to show.</param>
    private PreferencesViewModel(PreferencesViewModel live, AppSettings shown)
    {
        _services = live._services;
        OcrLanguages = live.OcrLanguages;
        Sharpness = SharpnessViewModel.Showing(_services, shown.Sharpness);
        _subscriptions.Add(Sharpness);
        Load(shown);
    }

    /// <summary>Gets the interface languages, named in their own language.</summary>
    public static IReadOnlyList<string> InterfaceLanguageOptions { get; } = UiText.CreateChoices([FollowDesktopKey, "English", "Français", "Deutsch", "简体中文", "العربية", "Español", "Português"]);

    /// <summary>Gets the choices of how the window draws. A choice the system cannot use falls to the next best, and the choice takes effect at the next start.</summary>
    public static IReadOnlyList<string> RenderBackendOptions { get; } = UiText.CreateChoices(["Automatic", "Direct3D 11", "Direct3D 12", "Vulkan", "Processor"]);

    /// <summary>Gets the colour scheme choices.</summary>
    public static IReadOnlyList<string> ColorSchemeOptions { get; } = UiText.CreateChoices([FollowDesktopKey, "Calm", "High contrast", "Dark", "Light"]);

    /// <summary>Gets the page colour choices.</summary>
    public static IReadOnlyList<string> PageToneOptions { get; } =
    UiText.CreateChoices(
        ["Match the colour scheme", "White", "Soft paper", "Calm night", "Dark", FollowDesktopKey, "Yellow on black", "Green on black", "White on black", "Custom colours"]);

    /// <summary>Gets the opening zoom choices in enum order.</summary>
    public static IReadOnlyList<string> OpeningZoomOptions { get; } = UiText.CreateChoices(["100%", "Fit width", "Fit page"]);

    /// <summary>Gets the tool bar choices.</summary>
    public static IReadOnlyList<string> ToolbarOptions { get; } = UiText.CreateChoices(["Text beside icons", "Icons only"]);

    /// <summary>Gets the file change choices.</summary>
    public static IReadOnlyList<string> FileChangeOptions { get; } = UiText.CreateChoices(["Reload automatically", "Ask before reloading"]);

    /// <summary>Gets the motion choices.</summary>
    public static IReadOnlyList<string> MotionOptions { get; } = UiText.CreateChoices([FollowDesktopKey, "Reduced", "Normal"]);

    /// <summary>Gets the text cursor choices.</summary>
    public static IReadOnlyList<string> CaretOptions { get; } = UiText.CreateChoices([FollowDesktopKey, "Steady", "Blinking"]);

    /// <summary>Gets the interface text size choices.</summary>
    public static IReadOnlyList<string> FontSizeOptions { get; } = UiText.CreateChoices([FollowDesktopKey, "9 pt", "10 pt", "11 pt", "12 pt", "14 pt", "16 pt"]);

    /// <summary>Gets the colours that can mark fillable form fields, in the order of <see cref="HighlightColors"/>.</summary>
    public static IReadOnlyList<string> FormHighlightColorOptions { get; } = UiText.CreateChoices(["Soft blue", "Soft yellow", "Soft green", "Soft pink", "Soft lilac", "Soft grey"]);

    /// <summary>Gets how strongly fillable form fields are marked, in the order of <see cref="HighlightOpacities"/>.</summary>
    public static IReadOnlyList<string> FormHighlightOpacityOptions { get; } = UiText.CreateChoices(["Off", "10%", "20%", "25% (standard)", "40%", "60%", "80%"]);

    /// <summary>Gets the Read Aloud voice choices, in the order of <see cref="SpeechEngineChoices"/>.</summary>
    public static IReadOnlyList<string> SpeechEngineOptions { get; } =
    UiText.CreateChoices(
        ["On this computer: MeloTTS, natural and private (Australian, British, American, Indian)", "On this computer: Kokoro (American, British)", "Azure AI Speech with your own key"]);

    /// <summary>Gets or sets the interface language to use on the next launch.</summary>
    [Reactive]
    public partial int InterfaceLanguage { get; set; }

    /// <summary>Gets the text recognition languages: which are used, and their packs to download or remove.</summary>
    public OcrLanguagesViewModel OcrLanguages { get; }

    /// <summary>Gets the text and image sharpness choices.</summary>
    public SharpnessViewModel Sharpness { get; }

    /// <summary>
    /// Gets the same choices as a new install has them, so a window can say what each setting starts as and put one back.
    /// Changing it changes nothing: it is only read.
    /// </summary>
    public PreferencesViewModel Defaults => _defaults ??= new(this, new());

    /// <summary>Gets or sets the Read Aloud engine index.</summary>
    [Reactive(nameof(UsesAzure))]
    public partial int SpeechEngine { get; set; }

    /// <summary>Gets a value indicating whether Azure AI Speech is chosen, which shows its key and region.</summary>
    public bool UsesAzure => _services.Settings.SpeechEngine == SpeechEngineChoice.Azure;

    /// <summary>Gets or sets the Azure Speech key.</summary>
    [Reactive]
    public partial string AzureKey { get; set; } = string.Empty;

    /// <summary>Gets or sets the timestamp server used when signing with a certificate; empty for none.</summary>
    [Reactive]
    public partial string TimestampServer { get; set; } = string.Empty;

    /// <summary>Gets or sets the name recorded as the author of new comments; empty uses the computer's user name.</summary>
    [Reactive]
    public partial string CommentAuthor { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether a document opens again at the page last read in it.</summary>
    [Reactive]
    public partial bool ReopenAtLastPage { get; set; }

    /// <summary>Gets or sets a value indicating whether a document's own opening page is followed.</summary>
    [Reactive]
    public partial bool FollowOpenAction { get; set; }

    /// <summary>Gets or sets a value indicating whether the panel a document asks for is shown.</summary>
    [Reactive]
    public partial bool FollowPageMode { get; set; }

    /// <summary>Gets or sets a value indicating whether the page layout and direction a document asks for are used.</summary>
    [Reactive]
    public partial bool FollowPageLayout { get; set; }

    /// <summary>Gets or sets a value indicating whether a document's own title is shown when it asks.</summary>
    [Reactive]
    public partial bool FollowDisplayDocTitle { get; set; }

    /// <summary>Gets or sets a value indicating whether the print choices a document asks for are the print defaults.</summary>
    [Reactive]
    public partial bool FollowPrintDefaults { get; set; }

    /// <summary>Gets or sets a value indicating whether the colours a document gives its bookmarks are ignored.</summary>
    [Reactive]
    public partial bool IgnoreOutlineColours { get; set; }

    /// <summary>Gets or sets a value indicating whether presenting shows the page transitions a document asks for.</summary>
    [Reactive]
    public partial bool FollowPageTransitions { get; set; }

    /// <summary>Gets or sets a value indicating whether presenting moves on after the time a page asks for.</summary>
    [Reactive]
    public partial bool FollowPageTimings { get; set; }

    /// <summary>Gets or sets a value indicating whether documents open with the keyboard text cursor on the page.</summary>
    [Reactive]
    public partial bool KeepKeyboardCursor { get; set; }

    /// <summary>Gets or sets a value indicating whether form fields underline misspelled words.</summary>
    [Reactive]
    public partial bool CheckSpelling { get; set; }

    /// <summary>Gets or sets a value indicating whether fonts that cannot be saved in a PDF are offered for typing, shown on screen only.</summary>
    [Reactive]
    public partial bool ShowPreviewOnlyFonts { get; set; }

    /// <summary>Gets or sets the Azure Speech region.</summary>
    [Reactive]
    public partial string AzureRegion { get; set; } = string.Empty;

    /// <summary>Gets or sets the index of how the window draws.</summary>
    [Reactive]
    public partial int RenderBackend { get; set; }

    /// <summary>Gets or sets the colour scheme index.</summary>
    [Reactive]
    public partial int ColorScheme { get; set; }

    /// <summary>Gets or sets the page colour index.</summary>
    [Reactive(nameof(UsesCustomPageTone))]
    public partial int PageTone { get; set; }

    /// <summary>Gets a value indicating whether the custom page colours are chosen, which shows their boxes.</summary>
    public bool UsesCustomPageTone => PageTone == (int)PageToneChoice.Custom;

    /// <summary>Gets or sets the custom paper colour as six hex digits.</summary>
    [Reactive(nameof(CustomToneContrast))]
    public partial string CustomPaper { get; set; } = string.Empty;

    /// <summary>Gets or sets the custom ink colour as six hex digits.</summary>
    [Reactive(nameof(CustomToneContrast))]
    public partial string CustomInk { get; set; } = string.Empty;

    /// <summary>Gets what to tell the user about the custom colours: their contrast, or how to write them.</summary>
    public string CustomToneContrast
    {
        get
        {
            if (!ColorMath.TryParseHex(CustomPaper, out var paper) || !ColorMath.TryParseHex(CustomInk, out var ink))
            {
                return UiText.Get("Write each colour as six hex digits, such as FFFF00.");
            }

            var ratio = ColorMath.Contrast(paper, ink);
            return UiText.Format("Contrast {0:0.0} to 1. {1}", ratio, (ratio >= ReadableContrast ? UiText.Get("Easy to read.") : UiText.Get("Below 7 to 1, which can be hard to read.")));
        }
    }

    /// <summary>Gets or sets the tool bar style index.</summary>
    [Reactive]
    public partial int Toolbar { get; set; }

    /// <summary>Gets or sets the zoom mode used for newly opened documents.</summary>
    [Reactive]
    public partial int OpeningZoom { get; set; }

    /// <summary>Gets or sets the file change action index.</summary>
    [Reactive]
    public partial int FileChange { get; set; }

    /// <summary>Gets or sets the motion index.</summary>
    [Reactive]
    public partial int Motion { get; set; }

    /// <summary>Gets or sets the text cursor index.</summary>
    [Reactive]
    public partial int Caret { get; set; }

    /// <summary>Gets or sets the interface text size index.</summary>
    [Reactive]
    public partial int FontSize { get; set; }

    /// <summary>Gets or sets the index of the colour that marks fillable form fields.</summary>
    [Reactive]
    public partial int FormHighlightColor { get; set; }

    /// <summary>Gets or sets the index of how strongly fillable form fields are marked.</summary>
    [Reactive]
    public partial int FormHighlightOpacity { get; set; }

    /// <summary>Gets the persisted culture code for a language selector index.</summary>
    /// <param name="index">The selected language index.</param>
    /// <returns>The culture code, or an empty string to follow the desktop.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static string GetInterfaceLanguageCode(int index) => InterfaceLanguageCodes[Math.Clamp(index, 0, InterfaceLanguageCodes.Length - 1)];

    /// <summary>
    /// Tells whether this computer can use one of the <see cref="RenderBackendOptions"/>. Direct3D is only on Windows, and
    /// Vulkan is on Windows and Linux. macOS draws with Metal, which is its automatic choice.
    /// </summary>
    /// <param name="index">The index of the choice.</param>
    /// <returns><see langword="true"/> when the choice can be used here.</returns>
    public static bool IsRenderBackendOffered(int index) => (RenderBackendSetting)index switch
    {
        RenderBackendSetting.Direct3D11 or RenderBackendSetting.Direct3D12 => OperatingSystem.IsWindows(),
        RenderBackendSetting.Vulkan => OperatingSystem.IsWindows() || OperatingSystem.IsLinux(),
        _ => true,
    };

    /// <summary>Gets the language selector index of a persisted culture code.</summary>
    /// <param name="code">The culture code, or an empty string for the desktop language.</param>
    /// <returns>The index, or 0 (follow the desktop) when the code is not offered.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int GetInterfaceLanguageIndex(string code) => Math.Max(0, Array.IndexOf(InterfaceLanguageCodes, code));

    /// <inheritdoc/>
    public void Dispose()
    {
        _defaults?.Dispose();
        _subscriptions.Dispose();
    }

    /// <inheritdoc/>
    void ILocalisationChildren.Refresh(HashSet<object> visited)
    {
        this.RaisePropertyChanged(nameof(CustomToneContrast));
        LocalisationRefresh.RefreshCore(_services, visited);
        LocalisationRefresh.RefreshCore(OcrLanguages, visited);
        LocalisationRefresh.RefreshCore(Sharpness, visited);
    }

    /// <summary>Asks the window to close; the choices are already applied.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Close()
    {
    }

    /// <summary>Finds the offered colour closest to a saved one, so a value from an older settings file still shows a choice.</summary>
    /// <param name="color">The saved colour as 0xRRGGBB.</param>
    /// <returns>The index of the closest offered colour.</returns>
    private static int NearestColor(uint color)
    {
        var best = 0;
        var bestDistance = long.MaxValue;
        for (var i = 0; i < HighlightColors.Length; i++)
        {
            var distance = ColorDistance(color, HighlightColors[i]);
            if (distance >= bestDistance)
            {
                continue;
            }

            best = i;
            bestDistance = distance;
        }

        return best;
    }

    /// <summary>Measures how far apart two colours are: the sum of the squared differences of their channels.</summary>
    /// <param name="first">The first colour as 0xRRGGBB.</param>
    /// <param name="second">The second colour as 0xRRGGBB.</param>
    /// <returns>The distance.</returns>
    private static long ColorDistance(uint first, uint second)
    {
        long total = 0;
        for (var shift = 0; shift < ColorBits; shift += ChannelBits)
        {
            var difference = (long)((first >> shift) & ChannelMask) - (long)((second >> shift) & ChannelMask);
            total += difference * difference;
        }

        return total;
    }

    /// <summary>Finds the offered opacity closest to a saved one.</summary>
    /// <param name="alpha">The saved opacity, 0 to 255.</param>
    /// <returns>The index of the closest offered opacity.</returns>
    private static int NearestOpacity(int alpha)
    {
        var best = 0;
        for (var i = 1; i < HighlightOpacities.Length; i++)
        {
            best = Math.Abs(HighlightOpacities[i] - alpha) < Math.Abs(HighlightOpacities[best] - alpha) ? i : best;
        }

        return best;
    }

    /// <summary>Loads each choice from settings.</summary>
    /// <param name="settings">The settings to show.</param>
    private void Load(AppSettings settings)
    {
        InterfaceLanguage = Math.Max(0, Array.IndexOf(InterfaceLanguageCodes, settings.InterfaceLanguage));
        SpeechEngine = Math.Max(0, Array.IndexOf(SpeechEngineChoices, settings.SpeechEngine));
        AzureKey = settings.AzureSpeechKey;
        TimestampServer = settings.TimestampServer;
        CommentAuthor = settings.CommentAuthor;
        ReopenAtLastPage = settings.ReopenAtLastPage;
        FollowOpenAction = settings.FollowOpenAction;
        FollowPageMode = settings.FollowPageMode;
        FollowPageLayout = settings.FollowPageLayout;
        FollowDisplayDocTitle = settings.FollowDisplayDocTitle;
        FollowPrintDefaults = settings.FollowPrintDefaults;
        IgnoreOutlineColours = settings.IgnoreOutlineColours;
        FollowPageTransitions = settings.FollowPageTransitions;
        FollowPageTimings = settings.FollowPageTimings;
        CheckSpelling = settings.CheckSpelling;
        KeepKeyboardCursor = settings.KeepKeyboardCursor;
        ShowPreviewOnlyFonts = settings.ShowPreviewOnlyFonts;
        AzureRegion = settings.AzureSpeechRegion;
        ColorScheme = (int)settings.ColorScheme;
        RenderBackend = (int)settings.RenderBackend;
        PageTone = (int)settings.PageTone;
        CustomPaper = ColorMath.ToHex(settings.CustomPaperColor);
        CustomInk = ColorMath.ToHex(settings.CustomInkColor);
        Toolbar = (int)settings.ToolbarStyle;
        OpeningZoom = (int)settings.DefaultZoomMode;
        FileChange = (int)settings.FileChangeAction;
        Motion = (int)settings.Motion;
        Caret = (int)settings.Caret;
        FontSize = settings.InterfaceFontSizePoints is { } points ? Math.Max(0, Array.IndexOf(FontSizes, points)) : 0;
        FormHighlightColor = NearestColor(settings.FormHighlightColor);
        FormHighlightOpacity = NearestOpacity(settings.FormHighlightAlpha);
    }

    /// <summary>Writes later changes of the display choices to the settings: motion, text cursor, text size and the form field tint.</summary>
    /// <param name="settings">The settings.</param>
    private void FollowDisplay(AppSettings settings)
    {
        Follow(this.WhenChanged(static x => x.Motion), index => settings.Motion = (MotionPreference)index);
        Follow(this.WhenChanged(static x => x.Caret), index => settings.Caret = (CaretPreference)index);
        Follow(
            this.WhenChanged(static x => x.FontSize),
                index =>
{
    var known = index > 0 && index < FontSizes.Length;
    settings.InterfaceFontSizePoints = known ? FontSizes[index] : null;
    if (!known && index != 0)
    {
        FontSize = 0;
    }
    });
        Follow(this.WhenChanged(static x => x.FormHighlightColor), index => settings.FormHighlightColor = HighlightColors[Math.Clamp(index, 0, HighlightColors.Length - 1)]);
        Follow(
            this.WhenChanged(static x => x.FormHighlightOpacity),
                index => settings.FormHighlightAlpha = HighlightOpacities[Math.Clamp(index, 0, HighlightOpacities.Length - 1)]);
    }

    /// <summary>Writes later changes of the reading and commenting choices to the settings.</summary>
    /// <param name="settings">The settings.</param>
    private void FollowReading(AppSettings settings)
    {
        Follow(this.WhenChanged(static x => x.CommentAuthor), author => settings.CommentAuthor = author);
        Follow(this.WhenChanged(static x => x.ReopenAtLastPage), reopen => settings.ReopenAtLastPage = reopen);
        Follow(this.WhenChanged(static x => x.FollowOpenAction), follow => settings.FollowOpenAction = follow);
        Follow(this.WhenChanged(static x => x.FollowPageMode), follow => settings.FollowPageMode = follow);
        Follow(this.WhenChanged(static x => x.FollowPageLayout), follow => settings.FollowPageLayout = follow);
        Follow(this.WhenChanged(static x => x.FollowDisplayDocTitle), follow => settings.FollowDisplayDocTitle = follow);
        Follow(this.WhenChanged(static x => x.FollowPrintDefaults), follow => settings.FollowPrintDefaults = follow);
        Follow(this.WhenChanged(static x => x.IgnoreOutlineColours), ignore => settings.IgnoreOutlineColours = ignore);
        Follow(this.WhenChanged(static x => x.FollowPageTransitions), follow => settings.FollowPageTransitions = follow);
        Follow(this.WhenChanged(static x => x.FollowPageTimings), follow => settings.FollowPageTimings = follow);
        Follow(this.WhenChanged(static x => x.CheckSpelling), check => settings.CheckSpelling = check);
        Follow(this.WhenChanged(static x => x.KeepKeyboardCursor), keep => settings.KeepKeyboardCursor = keep);
        Follow(this.WhenChanged(static x => x.ShowPreviewOnlyFonts), show => settings.ShowPreviewOnlyFonts = show);
    }

    /// <summary>Follows speech service credentials and the timestamp service address.</summary>
    /// <param name="settings">The settings receiving later changes.</param>
    private void FollowServices(AppSettings settings)
    {
        Follow(this.WhenChanged(static x => x.SpeechEngine), index =>
        {
            var clamped = Math.Clamp(index, 0, SpeechEngineChoices.Length - 1);
            settings.SpeechEngine = SpeechEngineChoices[clamped];
            if (clamped != index)
            {
                SpeechEngine = clamped;
            }
        });
        Follow(this.WhenChanged(static x => x.AzureKey), key =>
        {
            var trimmed = key.Trim();
            settings.AzureSpeechKey = trimmed;
            AzureKey = trimmed;
        });
        Follow(this.WhenChanged(static x => x.AzureRegion), region =>
        {
            var trimmed = region.Trim().ToLowerInvariant();
            settings.AzureSpeechRegion = trimmed;
            AzureRegion = trimmed;
        });
        Follow(this.WhenChanged(static x => x.TimestampServer), server =>
        {
            var trimmed = server.Trim();
            settings.TimestampServer = trimmed;
            TimestampServer = trimmed;
        });
    }

    /// <summary>Writes each later change of a choice to the settings, re-themes and saves.</summary>
    private void Follow()
    {
        var settings = _services.Settings;
        Follow(
            this.WhenChanged(static x => x.InterfaceLanguage),
            index =>
            {
                settings.InterfaceLanguage = InterfaceLanguageCodes[Math.Clamp(index, 0, InterfaceLanguageCodes.Length - 1)];
                settings.InterfaceLanguageAsked = true;
            });
        FollowServices(settings);
        FollowReading(settings);
        Follow(this.WhenChanged(static x => x.ColorScheme), index => settings.ColorScheme = (ColorSchemeChoice)index);
        Follow(this.WhenChanged(static x => x.RenderBackend), index => settings.RenderBackend = (RenderBackendSetting)index);
        Follow(this.WhenChanged(static x => x.PageTone), index =>
        {
            settings.PageTone = (PageToneChoice)index;
            settings.PageToneEnabled = true;
        });
        Follow(this.WhenChanged(static x => x.CustomPaper), text => settings.CustomPaperColor = ColorMath.TryParseHex(text, out var rgb) ? rgb : settings.CustomPaperColor);
        Follow(this.WhenChanged(static x => x.CustomInk), text => settings.CustomInkColor = ColorMath.TryParseHex(text, out var rgb) ? rgb : settings.CustomInkColor);
        Follow(this.WhenChanged(static x => x.Toolbar), index => settings.ToolbarStyle = (ToolbarStyle)index);
        Follow(this.WhenChanged(static x => x.OpeningZoom), index =>
        {
            var clamped = Math.Clamp(index, 0, OpeningZoomOptions.Count - 1);
            settings.DefaultZoomMode = (ZoomMode)clamped;
            if (clamped != index)
            {
                OpeningZoom = clamped;
            }
        });
        Follow(this.WhenChanged(static x => x.FileChange), index => settings.FileChangeAction = (FileChangeAction)index);
        FollowDisplay(settings);
    }

    /// <summary>Applies each later value of a choice, then re-themes and saves.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="source">The choice's changes; the first value is the loaded one and is skipped.</param>
    /// <param name="change">Writes the value to the settings.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Follow<T>(IObservable<T> source, Action<T> change) =>
        _subscriptions.Add(source.Skip(1).SubscribeSafe(
            value =>
            {
                change(value);
                _services.ApplySettings();
            },
            ErrorTrace.Write));
}
