// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperCodecs.Imaging;
using HyperPdf.Core.Layout;
using HyperPdf.Core.Settings;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Preferences;

/// <summary>
/// The comfort settings (docs/COMFORT.md, rule 12). The window tries choices out: how the app and its pages would look shows at once, and
/// nothing is kept until the choices are applied. The list indexes match the explicit values of the settings enums.
/// </summary>
[DebuggerDisplay("PreferencesViewModel: Preferences")]
public sealed partial class PreferencesViewModel : ReactiveObject, IDisposable, ILocalisationChildren
{
    /// <summary>The resource key for the desktop preference.</summary>
    private const string FollowDesktopKey = "Follow the desktop";

    /// <summary>The contrast ratio the comfort rules ask of text.</summary>
    private const double ReadableContrast = 7;

    /// <summary>The culture names in the order offered by the interface language selector.</summary>
    private static readonly string[] LanguageCodes = [string.Empty, "en", "fr", "de", "zh-Hans", "ar", "es", "pt"];

    /// <summary>The form field tint opacities offered, 0 to 255.</summary>
    private static readonly int[] TintOpacities = [0, 26, 51, 64, 102, 153, 204];

    /// <summary>The interface text sizes offered, in points; index 0 follows the desktop.</summary>
    private static readonly double[] FontSizes = [0, 9, 10, 11, 12, 14, 16];

    /// <summary>The engines in the order they are offered: MeloTTS first, as the default.</summary>
    private static readonly SpeechEngineChoice[] SpeechEngineChoices = [SpeechEngineChoice.OnDevice, SpeechEngineChoice.Kokoro, SpeechEngineChoice.Azure];

    /// <summary>The ways this system can draw the window, in the order they are offered.</summary>
    private static readonly RenderBackendSetting[] RenderBackends = PreferenceChoices.RenderBackendsFor(OperatingSystem.IsWindows(), OperatingSystem.IsLinux());

    /// <summary>The services.</summary>
    private readonly AppServices _services;

    /// <summary>The settings being tried, which become the app's when they are applied.</summary>
    private readonly AppSettings _draft;

    /// <summary>Subscriptions writing each choice to the settings being tried.</summary>
    private readonly MultipleDisposable _subscriptions = [];

    /// <summary>Emits whether there is something to apply; enables Apply.</summary>
    private readonly IObservable<bool> _canApply;

    /// <summary>Whether the choices are being shown from the settings, which chooses nothing.</summary>
    private bool _loading;

    /// <summary>Initializes a new instance of the <see cref="PreferencesViewModel"/> class.</summary>
    /// <param name="services">The application services.</param>
    public PreferencesViewModel(AppServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        _services = services;
        _draft = PreferenceSettings.Draft(services.Settings);
        _canApply = this.WhenChanged(static vm => vm.HasChanges);
        Preview = new(services);
        OcrLanguages = new(services, _draft, TellChanged);
        Voices = new(services);
        Sharpness = new(services, _draft, ShowSharpness);
        _subscriptions.Add(Preview);
        _subscriptions.Add(OcrLanguages);
        _subscriptions.Add(Voices);
        _subscriptions.Add(Sharpness);
        Load(_draft);
        Follow();
        Preview.Show(services.Settings, _draft);
    }

    /// <summary>Gets the interface languages, named in their own language.</summary>
    public static IReadOnlyList<string> InterfaceLanguageOptions { get; } = UiText.CreateChoices([FollowDesktopKey, "English", "Français", "Deutsch", "简体中文", "العربية", "Español", "Português"]);

    /// <summary>Gets the choices of how the window draws that this system has. The choice takes effect at the next start.</summary>
    public static IReadOnlyList<string> RenderBackendOptions { get; } = UiText.CreateChoices(Array.ConvertAll(RenderBackends, PreferenceChoices.NameOf));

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

    /// <summary>Gets the colours offered to mark fillable form fields, as 0xAARRGGBB; the first is the default.</summary>
    public static IReadOnlyList<uint> FormHighlightColors { get; } = [0xFF7FB2E5U, 0xFFEBDC96U, 0xFFB4DCB4U, 0xFFE6B4C8U, 0xFFCDB9E6U, 0xFFC8C8C8U];

    /// <summary>Gets the names of <see cref="FormHighlightColors"/>.</summary>
    public static IReadOnlyList<string> FormHighlightColorNames { get; } = UiText.CreateChoices(["Soft blue", "Soft yellow", "Soft green", "Soft pink", "Soft lilac", "Soft grey"]);

    /// <summary>Gets the colours offered for custom paper and ink, as 0xAARRGGBB: light ones, then dark ones.</summary>
    public static IReadOnlyList<uint> PageColours { get; } =
        [0xFFFFFFFFU, 0xFFFBF6E9U, 0xFFF4ECD8U, 0xFFE4EEF6U, 0xFFFFFF00U, 0xFF33FF33U, 0xFF000000U, 0xFF1E1E1EU, 0xFF3A3A3AU, 0xFF4B3621U, 0xFF102040U, 0xFF123524U];

    /// <summary>Gets the names of <see cref="PageColours"/>.</summary>
    public static IReadOnlyList<string> PageColourNames { get; } =
        UiText.CreateChoices(["White", "Cream", "Sand", "Pale blue", "Yellow", "Bright green", "Black", "Near black", "Dark grey", "Dark brown", "Navy", "Dark green"]);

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

    /// <summary>Gets the voices that run on this computer, to download or delete.</summary>
    public VoicePacksViewModel Voices { get; }

    /// <summary>Gets the text and image sharpness choices.</summary>
    public SharpnessViewModel Sharpness { get; }

    /// <summary>Gets the sample pages drawn with the choices being tried.</summary>
    public SettingsPreviewViewModel Preview { get; }

    /// <summary>Gets a value indicating whether a choice was changed and not applied yet.</summary>
    [Reactive]
    public partial bool HasChanges { get; private set; }

    /// <summary>Gets or sets the Read Aloud engine index.</summary>
    [Reactive(nameof(UsesAzure))]
    public partial int SpeechEngine { get; set; }

    /// <summary>Gets a value indicating whether Azure AI Speech is chosen, which shows its key and region.</summary>
    public bool UsesAzure => _draft.SpeechEngine == SpeechEngineChoice.Azure;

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

    /// <summary>Gets or sets a value indicating whether the viewer looks for new versions by itself.</summary>
    [Reactive]
    public partial bool CheckForUpdates { get; set; }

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

    /// <summary>Gets or sets the custom paper colour as 0xAARRGGBB.</summary>
    [Reactive(nameof(CustomToneContrast))]
    public partial uint CustomPaper { get; set; }

    /// <summary>Gets or sets the custom ink colour as 0xAARRGGBB.</summary>
    [Reactive(nameof(CustomToneContrast))]
    public partial uint CustomInk { get; set; }

    /// <summary>Gets what to tell the user about the custom colours: how well the ink shows on the paper.</summary>
    public string CustomToneContrast
    {
        get
        {
            var ratio = ColorMath.Contrast(PreferenceColours.ToRgb(CustomPaper), PreferenceColours.ToRgb(CustomInk));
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

    /// <summary>Gets or sets the colour that marks fillable form fields, as 0xAARRGGBB.</summary>
    [Reactive]
    public partial uint FormHighlightColor { get; set; }

    /// <summary>Gets or sets the index of how strongly fillable form fields are marked.</summary>
    [Reactive]
    public partial int FormHighlightOpacity { get; set; }

    /// <summary>Gets the form field tint opacities offered, 0 to 255, in the order of <see cref="FormHighlightOpacityOptions"/>.</summary>
    internal static ReadOnlySpan<int> HighlightOpacities => TintOpacities;

    /// <summary>Gets the codes of the languages offered, starting with the system's own.</summary>
    internal static ReadOnlySpan<string> InterfaceLanguageCodes => LanguageCodes;

    /// <inheritdoc/>
    public void Dispose()
    {
        _subscriptions.Dispose();

        // Choices that were tried and not applied are forgotten, so the app looks as its settings say.
        _services.PreviewLook(null);
    }

    /// <inheritdoc/>
    void ILocalisationChildren.Refresh(HashSet<object> visited)
    {
        this.RaisePropertyChanged(nameof(CustomToneContrast));
        LocalisationRefresh.RefreshCore(_services, visited);
        LocalisationRefresh.RefreshCore(OcrLanguages, visited);
        LocalisationRefresh.RefreshCore(Voices, visited);
        LocalisationRefresh.RefreshCore(Sharpness, visited);
    }

    /// <summary>Keeps the choices and goes on with the window open.</summary>
    [ReactiveCommand(CanExecute = nameof(_canApply))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Apply() => Keep();

    /// <summary>Keeps the choices as the window closes.</summary>
    [ReactiveCommand]
    private void Accept()
    {
        if (HasChanges)
        {
            Keep();
        }
    }

    /// <summary>Puts every choice back to what a new install has. Like any other change, it is kept only when it is applied.</summary>
    [ReactiveCommand]
    private void ResetAll()
    {
        PreferenceSettings.Reset(_draft);
        Load(_draft);
        Sharpness.Reload();
        TellChanged();
    }

    /// <summary>Makes the choices the app's settings, and saves them.</summary>
    private void Keep()
    {
        PreferenceSettings.Copy(_services.Settings, _draft);
        HasChanges = false;
        _services.ApplySettings();
        Preview.Show(_services.Settings, _draft);
    }

    /// <summary>Shows how the app and its pages look with the choices as they now are.</summary>
    private void TellChanged()
    {
        HasChanges = true;
        _services.PreviewLook(_draft);
        Preview.Show(_services.Settings, _draft);
    }

    /// <summary>Shows how pages look with the sharpness choices as they now are, on the sample that has what changed.</summary>
    /// <param name="demonstration">What changed.</param>
    private void ShowSharpness(SharpnessDemonstration demonstration)
    {
        Preview.Bring(demonstration);
        TellChanged();
    }

    /// <summary>Shows settings as the choices made, without that counting as choosing.</summary>
    /// <param name="settings">The settings to show.</param>
    private void Load(AppSettings settings)
    {
        _loading = true;
        LoadBehaviour(settings);
        LoadLook(settings);
        _loading = false;
    }

    /// <summary>Shows the choices about what the app does.</summary>
    /// <param name="settings">The settings to show.</param>
    private void LoadBehaviour(AppSettings settings)
    {
        InterfaceLanguage = PreferenceChoices.GetInterfaceLanguageIndex(settings.InterfaceLanguage);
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
        CheckForUpdates = settings.CheckForUpdates;
        KeepKeyboardCursor = settings.KeepKeyboardCursor;
        ShowPreviewOnlyFonts = settings.ShowPreviewOnlyFonts;
        AzureRegion = settings.AzureSpeechRegion;
        OpeningZoom = (int)settings.DefaultZoomMode;
        FileChange = (int)settings.FileChangeAction;
    }

    /// <summary>Shows the choices about how the app and its pages look.</summary>
    /// <param name="settings">The settings to show.</param>
    private void LoadLook(AppSettings settings)
    {
        ColorScheme = (int)settings.ColorScheme;
        RenderBackend = Math.Max(0, Array.IndexOf(RenderBackends, settings.RenderBackend));
        PageTone = (int)settings.PageTone;
        CustomPaper = PreferenceColours.ToArgb(settings.CustomPaperColor);
        CustomInk = PreferenceColours.ToArgb(settings.CustomInkColor);
        Toolbar = (int)settings.ToolbarStyle;
        Motion = (int)settings.Motion;
        Caret = (int)settings.Caret;
        FontSize = settings.InterfaceFontSizePoints is { } points ? Math.Max(0, Array.IndexOf(FontSizes, points)) : 0;
        FormHighlightColor = PreferenceColours.ToArgb(settings.FormHighlightColor);
        FormHighlightOpacity = PreferenceChoices.NearestOpacity(settings.FormHighlightAlpha);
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
        Follow(this.WhenChanged(static x => x.FormHighlightColor), argb => settings.FormHighlightColor = PreferenceColours.ToRgb(argb));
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
        Follow(this.WhenChanged(static x => x.CheckForUpdates), check => settings.CheckForUpdates = check);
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

    /// <summary>Writes each later change of a choice to the settings being tried, and shows how it looks.</summary>
    private void Follow()
    {
        var settings = _draft;
        Follow(
            this.WhenChanged(static x => x.InterfaceLanguage),
            index =>
            {
                settings.InterfaceLanguage = PreferenceChoices.GetInterfaceLanguageCode(index);
                settings.InterfaceLanguageAsked = true;
            });
        FollowServices(settings);
        FollowReading(settings);
        Follow(this.WhenChanged(static x => x.ColorScheme), index => settings.ColorScheme = (ColorSchemeChoice)index);
        Follow(this.WhenChanged(static x => x.RenderBackend), index => settings.RenderBackend = RenderBackends[Math.Max(0, index)]);
        Follow(this.WhenChanged(static x => x.PageTone), index =>
        {
            settings.PageTone = (PageToneChoice)index;
            settings.PageToneEnabled = true;
        });
        Follow(this.WhenChanged(static x => x.CustomPaper), argb => settings.CustomPaperColor = PreferenceColours.ToRgb(argb));
        Follow(this.WhenChanged(static x => x.CustomInk), argb => settings.CustomInkColor = PreferenceColours.ToRgb(argb));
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

    /// <summary>Takes each later value of a choice, then shows how it looks.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="source">The choice's changes; the first value is the loaded one and is skipped.</param>
    /// <param name="change">Writes the value to the settings.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Follow<T>(IObservable<T> source, Action<T> change) =>
        _subscriptions.Add(source.Skip(1).SubscribeSafe(
            value =>
            {
                if (_loading)
                {
                    return;
                }

                change(value);
                TellChanged();
            },
            ErrorTrace.Write));
}
