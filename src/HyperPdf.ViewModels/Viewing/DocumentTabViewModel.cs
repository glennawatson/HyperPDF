// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using HyperCodecs.Playback;
using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Forms;
using HyperPdf.Core.Geometry;
using HyperPdf.Core.Layout;
using HyperPdf.Core.Navigation;
using HyperPdf.Core.Printing;
using HyperPdf.Core.Reading;
using HyperPdf.Core.Rendering;
using HyperPdf.Core.Text;
using HyperPdf.ViewModels.Dialogs;
using HyperPdf.ViewModels.FormFilling;
using HyperPdf.ViewModels.Markup;
using HyperPdf.ViewModels.Reading;
using HyperPdf.ViewModels.Services;
using HyperPdf.ViewModels.Sidebar;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Controls.Sheets;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.Primitives.Extensions;
using ReactiveUI.Primitives.Signals;
using ReactiveUI.SourceGenerators;
using MenuEntry = HyperPdf.ViewModels.Dialogs.MenuEntry;
using RenderClient = HyperPdf.Core.Rendering.RenderClient;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>
/// One open document. A tab is cheap until it is first shown: the native document is opened on demand through the
/// <see cref="DocumentPool"/> and may be closed again while the tab is in the background.
/// </summary>
[DebuggerDisplay("DocumentTabViewModel: {FileName}")]
public sealed partial class DocumentTabViewModel : ReactiveObject, IDisposable, ILocalisationChildren
{
    /// <summary>The width of tab hover previews, in device independent pixels.</summary>
    private const double PreviewSize = 180;

    /// <summary>Percent multiplier.</summary>
    private const double Percent = 100;

    /// <summary>What the tab shows after the title of a document with changes that are not saved.</summary>
    private const string UnsavedMark = " •";

    /// <summary>How long the current page must stay put before the thumbnail follows it.</summary>
    private static readonly TimeSpan ThumbnailDelay = TimeSpan.FromMilliseconds(100);

    /// <summary>Whether Back has somewhere to go.</summary>
    private readonly IObservable<bool> _canGoBack;

    /// <summary>Whether Forward has somewhere to go.</summary>
    private readonly IObservable<bool> _canGoForward;

    /// <summary>The optional page rulers, guides and grid.</summary>
    private PageGuidesViewModel? _guides;

    /// <summary>The shared signals over the tab that stay connected while the tab is in use, by what names each.</summary>
    private Dictionary<object, KeptSignal>? _keptSignals;

    /// <summary>Gives each part made on first use that a window can wait for, those made already and then each as it is made.</summary>
    private ReplaySignal<object>? _partMakes;

    /// <summary>The rounded zoom percent <see cref="ZoomText"/> shows, so a zoom frame that keeps it builds no new text.</summary>
    private int _zoomPercent = (int)Percent;

    /// <summary>The commands that save a changed copy, once used.</summary>
    private TabCopyActionSet? _copies;

    /// <summary>Links to other files, once used.</summary>
    private TabFileLinks? _links;

    /// <summary>The Read Aloud state, once used.</summary>
    private ReadAloudViewModel? _readAloud;

    /// <summary>Focus Mode, once used.</summary>
    private FocusModeViewModel? _focusMode;

    /// <summary>The layers panel, once used.</summary>
    private LayersViewModel? _layers;

    /// <summary>The tags panel, once used.</summary>
    private TagsViewModel? _tags;

    /// <summary>Edit mode, made when first used.</summary>
    private PageContentEditViewModel? _contentEdit;

    /// <summary>The tools that add decorations to the pages, made on first use.</summary>
    private PageDecorationViewModel? _decorations;

    /// <summary>The form design, made on first use.</summary>
    private FormDesignViewModel? _formDesign;

    /// <summary>The colour separation bar, once used.</summary>
    private PageSeparationViewModel? _separations;

    /// <summary>The measuring tool, once used.</summary>
    private MeasureViewModel? _measure;

    /// <summary>The bookmark editing state, created on first use.</summary>
    private OutlineEditViewModel? _outlineEditing;

    /// <summary>The search panel, created only when first used.</summary>
    private SearchViewModel? _search;

    /// <summary>The existing Media state, created on first use.</summary>
    private DocumentMediaViewModel? _media;

    /// <summary>The existing Parts state, created on first use.</summary>
    private DocumentPartsViewModel? _parts;

    /// <summary>The existing Attachments state, created on first use.</summary>
    private AttachmentsViewModel? _attachments;

    /// <summary>The existing PagePresentation state, created on first use.</summary>
    private PagePresentationViewModel? _pagePresentation;

    /// <summary>The existing Signatures state, created on first use.</summary>
    private SignaturesViewModel? _signatures;

    /// <summary>The existing Forms state, created on first use.</summary>
    private FormsViewModel? _forms;

    /// <summary>The existing FillAndSign state, created on first use.</summary>
    private FillAndSignViewModel? _fillAndSign;

    /// <summary>The existing Printing state, created on first use.</summary>
    private TabPrintingViewModel? _printing;

    /// <summary>The resource identity of the displayed PreviewCaption.</summary>
    private LocalizedMessage _localizedPreviewCaption = LocalizedMessage.Literal(string.Empty);

    /// <summary>The resource identity of the displayed ErrorMessage.</summary>
    private LocalizedMessage _localizedErrorMessage;

    /// <summary>The resource identity of the displayed CertificateError.</summary>
    private LocalizedMessage _localizedCertificateError;

    /// <summary>The resource identity of the displayed Notice.</summary>
    private LocalizedMessage _localizedNotice;

    /// <summary>The renderer of the hover preview's picture, while a preview is shown.</summary>
    private PagePictureQueue? _previewPictures;

    /// <summary>Initializes a new instance of the <see cref="DocumentTabViewModel"/> class.</summary>
    /// <param name="source">The document source.</param>
    /// <param name="services">The application services.</param>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> or <paramref name="services"/> is <see langword="null"/>.</exception>
    public DocumentTabViewModel(DocumentSource source, AppServices services)
    {
        ArgumentNullException.ThrowIfNull(source);
        Source = source;
        KeptServices = services ?? throw new ArgumentNullException(nameof(services));
        FileName = Path.GetFileName(source.FilePath);
        Title = FileName;
        WindowName = FileName;
        ZoomMode = services.Settings.DefaultZoomMode;
        LayoutMode = services.Settings.DefaultLayoutMode;
        SidebarVisible = services.Settings.ShowSidebar;
        PageTone = services.CurrentTheme.PageTone;
        IsCaretMode = services.Settings.KeepKeyboardCursor;
        _canGoBack = this.WhenChanged(static vm => vm.CanGoBack);
        _canGoForward = this.WhenChanged(static vm => vm.CanGoForward);
        Notices = new(source);

        // Closing the tab first closes the windows saving a copy, then stops its own work (text recognition, form
        // actions, selected work) and lets go of the tiles; the parts made later are released after these.
        var lifetime = new CancellationDisposable();
        LifetimeToken = lifetime.Token;
        Subscriptions.Add(Scope.Create(CloseCopyWindows));
        Subscriptions.Add(lifetime);

        // While the tab is selected, its open, search and rendering work runs under one token; deselecting the tab or
        // closing it ends that work.
        Subscriptions.Add(
            this.WhenChanged(static t => t.IsSelected).DistinctUntilChanged().SwitchMap(
                    selected => selected
                        ? Signal.Using(
                    StartSelectedWork,
                    static work => work.Loading)
                        : Signal.Never<RxVoid>()).SubscribeSafeErrors(ErrorTrace.Write));
        Subscriptions.Add(Scope.Create(ReleaseTiles));
        Subscriptions.Add(this.WhenChanged(static x => x.Zoom).Skip(1).SubscribeSafe(ShowZoomText, ErrorTrace.Write));

        // The first value of each property is its current state, which needs no reaction.
        Subscriptions.Add(this.WhenChanged(static x => x.CurrentPageIndex).Skip(1).SubscribeSafe(this.FollowCurrentPage, ErrorTrace.Write));
        Subscriptions.Add(this.WhenChanged(static x => x.Destination).Skip(1).SubscribeSafe(place => CurrentPageIndex = PageDestinations.PageFor(in place, PageCount), ErrorTrace.Write));
        Subscriptions.Add(this.WhenChanged(static x => x.CurrentPageIndex).Skip(1).Throttle(ThumbnailDelay, RxSchedulers.MainThreadScheduler).SubscribeSafe(this.SelectThumbnailOf, ErrorTrace.Write));

        // The annotation list is read again each time its panel opens.
        Subscriptions.Add(this.WhenChanged(static x => x.SidebarMode).Skip(1).SubscribeSafe(_ => ShowSidebarPane(), ErrorTrace.Write));

        Subscriptions.Add(this.FollowPicks());
        Subscriptions.Add(this.FollowPagePictures());

        Subscriptions.Add(_isTextFormatShownHelper = this.AnnotatingChanges.CombineLatest(this.FillingChanges, this.WritingChanges, static (a, f, w) => (a || f) && w)
            .ToProperty(this, static vm => vm.IsTextFormatShown));

        // Each part that draws on the pages keeps its latest change. The changed tiles are dropped before the version
        // moves on, so views that redraw for the new version never draw a tile from before the change.
        _contentVersionHelper = Signal.Merge(
            this.WhenChanged(static vm => vm.LastPageChange),
            this.WhenChanged(static vm => vm.AnnotationsInUse).KeepNotNull().SwitchMap(static marks => marks.WhenChanged(static m => m.LastPageChange)),
            this.WhenChanged(static vm => vm.Forms.LastPageChange),
            MadeParts.OfType<LayersViewModel>().Take(1).SwitchMap(static layers => layers.WhenChanged(static l => l.LastPageChange)),
            this.WhenChanged(static vm => vm.TextRecognitionInUse).KeepNotNull().SwitchMap(static recognition => recognition.WhenChanged(static r => r.LastPageChange)))
            .Where(static change => change.IsChange)
            .Do(DropChangedTiles)
            .Scan(0, static (version, _) => version + 1)
            .ToProperty(this, static vm => vm.ContentVersion);
        Subscriptions.Add(_contentVersionHelper);
        Subscriptions.Add(FollowPageMarks());
        Subscriptions.Add(FollowPageStructure());
        Subscriptions.Add(this.FollowPointerMode());

        // The file watcher reports on its own thread; the tab answers on the UI thread.
        Subscriptions.Add(FileWatch.Changes.ObserveOn(RxSchedulers.MainThreadScheduler).SubscribeSafe(_ => CheckChangedFile(), ErrorTrace.Write));
    }

    /// <summary>Gets the width of the hover preview of a tab.</summary>
    public static double PreviewWidth => PreviewSize;

    /// <summary>Gets a value indicating whether the text format row is shown: while the Annotate or Fill &amp; Sign tools work on text.</summary>
    [ObservableAsProperty]
    public partial bool IsTextFormatShown { get; }

    /// <summary>
    /// Gets the place the reader last asked to go, which the pages scroll to. Each request is a new value, so asking for
    /// the same place twice scrolls there twice.
    /// </summary>
    [Reactive]
    public partial NavigationRequest Destination { get; internal set; }

    /// <summary>Gets a number that changes each time the document's pages are read again, after it loads, reloads or its pages change, so views lay them out again.</summary>
    [Reactive]
    public partial int LayoutVersion { get; internal set; }

    /// <summary>Gets a number that changes each time what is drawn on the pages changes, for example after annotating, so views redraw them.</summary>
    [ObservableAsProperty]
    public partial int ContentVersion { get; }

    /// <summary>Gets the tab's own latest change to what the pages show, such as a reopened document or rearranged pages.</summary>
    [Reactive]
    public partial PageChange LastPageChange { get; internal set; }

    /// <summary>Gets the request to open a web or mail link with the desktop's default app.</summary>
    public Interaction<Uri, RxVoid> OpenLinkInteraction { get; } = new();

    /// <summary>Gets the document source.</summary>
    public DocumentSource Source { get; }

    /// <summary>Gets the render hub.</summary>
    public RenderHub RenderHub => KeptServices.RenderHub;

    /// <summary>Gets a value indicating whether the reader asked for movement to be reduced, so views jump instead of easing.</summary>
    public bool ReduceMotion => KeptServices.CurrentTheme.ReduceMotion;

    /// <summary>Gets the identity this view's tiles carry; the second view of a split document keeps its tiles apart from the first.</summary>
    public int TileId => TabTiles.IdFor(Source.Id, IsSecondaryView);

    /// <summary>Gets the render client used by the page canvas.</summary>
    public RenderClient CanvasClient { get; } = new();

    /// <summary>Gets the render client used by sidebar thumbnails.</summary>
    public RenderClient ThumbnailClient { get; } = new();

    /// <summary>Gets the token that is cancelled when the tab is disposed; work on the tab's document that is not tied to selection uses it.</summary>
    public CancellationToken LifetimeToken { get; }

    /// <summary>Gets the token for work requested while this tab is selected.</summary>
    public CancellationToken SelectedWorkToken { get; private set; } = CancellationToken.None;

    /// <summary>Gets or sets a value indicating whether the window shows this tab, which runs its open, search and rendering work.</summary>
    [Reactive]
    public partial bool IsSelected { get; set; }

    /// <summary>Gets the navigation history.</summary>
    public NavigationHistory History { get; } = new();

    /// <summary>Gets the search state, created on first use.</summary>
    public SearchViewModel Search => _search ?? Made(out _search, Owned(new SearchViewModel(this)), nameof(SearchIfMade));

    /// <summary>Gets the search once it has been used, or <see langword="null"/> before. Reading it does not make it.</summary>
    public SearchViewModel? SearchIfMade => _search;

    /// <summary>Gets the file path.</summary>
    public string FilePath => Source.FilePath;

    /// <summary>Gets the file name.</summary>
    public string FileName { get; }

    /// <summary>Gets the folder the file is in.</summary>
    public string Folder => Path.GetDirectoryName(Source.FilePath) ?? string.Empty;

    /// <summary>Gets a value indicating whether Back can return to a place the reader jumped from.</summary>
    [Reactive]
    public partial bool CanGoBack { get; internal set; }

    /// <summary>Gets a value indicating whether Forward can return to a place the reader went back from.</summary>
    [Reactive]
    public partial bool CanGoForward { get; internal set; }

    /// <summary>Gets the page shown in the hover preview: the page the tab was on when the preview was prepared.</summary>
    [Reactive]
    public partial int PreviewPageIndex { get; private set; }

    /// <summary>Gets the height of the hover preview, following the page's shape.</summary>
    [Reactive]
    public partial double PreviewHeight { get; private set; }

    /// <summary>Gets the hover preview caption, for example "Page 3 of 40".</summary>
    public string PreviewCaption { get => _localizedPreviewCaption.Value ?? string.Empty; private set => SetPreviewCaption(LocalizedMessage.Literal(value)); }

    /// <summary>Gets the document title.</summary>
    [Reactive(nameof(TabHeader))]
    public partial string Title { get; internal set; }

    /// <summary>Gets the name the window shows for the document: its own title when it asks for that and the reader allows it, otherwise the file name.</summary>
    [Reactive]
    public partial string WindowName { get; internal set; }

    /// <summary>Gets a value indicating whether the document has been opened at least once.</summary>
    [Reactive]
    public partial bool IsLoaded { get; internal set; }

    /// <summary>Gets the error shown when the document could not be opened.</summary>
    public string? ErrorMessage { get => _localizedErrorMessage.Value; private set => SetErrorMessage(LocalizedMessage.Literal(value)); }

    /// <summary>Gets a value indicating whether a password is required.</summary>
    [Reactive]
    public partial bool NeedsPassword { get; internal set; }

    /// <summary>Gets a value indicating whether opening requires a recipient certificate.</summary>
    [Reactive]
    public partial bool NeedsCertificate { get; internal set; }

    /// <summary>Gets or sets the password being typed.</summary>
    [Reactive]
    public partial string PasswordEntry { get; set; } = string.Empty;

    /// <summary>Gets or sets the PKCS #12 certificate file chosen to unlock this document.</summary>
    [Reactive]
    public partial string CertificatePathEntry { get; set; } = string.Empty;

    /// <summary>Gets or sets the certificate file password being typed.</summary>
    [Reactive]
    public partial string CertificatePasswordEntry { get; set; } = string.Empty;

    /// <summary>Gets the reason a certificate open failed, or null.</summary>
    public string? CertificateError { get => _localizedCertificateError.Value; private set => SetCertificateError(LocalizedMessage.Literal(value)); }

    /// <summary>Gets the request to choose a PKCS #12 certificate file.</summary>
    public Interaction<RxVoid, string?> CertificateBrowseInteraction { get; } = new();

    /// <summary>Gets the number of pages.</summary>
    [Reactive(nameof(PageCountText))]
    public partial int PageCount { get; internal set; }

    /// <summary>Gets the zero based page shown in the middle of the viewport.</summary>
    [Reactive]
    public partial int CurrentPageIndex { get; internal set; }

    /// <summary>Gets or sets the text in the page number box.</summary>
    [Reactive]
    public partial string PageEntry { get; set; } = string.Empty;

    /// <summary>Gets the last reported scroll position.</summary>
    public DocumentPosition Position { get; private set; }

    /// <summary>Gets the zoom factor, 1 being 100%.</summary>
    [Reactive]
    public partial double Zoom { get; private set; } = 1;

    /// <summary>Gets the zoom as display text; it changes only when the rounded percent does, not on every easing frame.</summary>
    public string ZoomText
    {
        get;
        private set => this.RaiseAndSetIfChanged(ref field, value);
    } = ZoomLabel.Format((int)Percent);

    /// <summary>Gets or sets how the zoom is chosen.</summary>
    [Reactive]
    public partial ZoomMode ZoomMode { get; set; }

    /// <summary>Gets or sets the page arrangement.</summary>
    [Reactive(nameof(Arrangement))]
    public partial PageLayoutMode LayoutMode { get; set; }

    /// <summary>Gets or sets the direction pages are laid out and scrolled in.</summary>
    [Reactive(nameof(Arrangement))]
    public partial ScrollMode ScrollMode { get; set; }

    /// <summary>Gets or sets a value indicating whether two page spreads read right to left, as the document asks and the reader allows.</summary>
    [Reactive]
    public partial bool RightToLeft { get; set; }

    /// <summary>Gets or sets the print defaults the document asks for and the reader allows, or <see langword="null"/> when the print window starts with the viewer's own.</summary>
    public PrintDefaults? PrintDefaults { get; set; }

    /// <summary>Gets or sets a value indicating whether a text cursor is moved through the page with the arrow keys (F7).</summary>
    [Reactive]
    public partial bool IsCaretMode { get; set; }

    /// <summary>Gets or sets a value indicating whether pages are shown one at a time instead of scrolling continuously.</summary>
    [Reactive]
    public partial bool IsPageByPage { get; set; }

    /// <summary>Gets a value indicating whether the document is being presented: full screen, one page at a time, nothing else on screen.</summary>
    [Reactive(nameof(ShowsToolBars))]
    public partial bool IsPresenting { get; internal set; }

    /// <summary>
    /// Gets a value indicating whether read mode is on: the tool bars and sidebar are put away so the pages fill the
    /// window. A small bar offers the way back.
    /// </summary>
    [Reactive(nameof(ShowsToolBars))]
    public partial bool IsReading { get; internal set; }

    /// <summary>Gets a value indicating whether the tool bars are shown: not while presenting or reading.</summary>
    public bool ShowsToolBars => !IsPresenting && !IsReading;

    /// <summary>Gets or sets the page rotation.</summary>
    [Reactive]
    public partial PageRotation Rotation { get; set; }

    /// <summary>Gets or sets the paper and ink colours pages are drawn with.</summary>
    [Reactive]
    public partial PageTone PageTone { get; set; } = PageTone.None;

    /// <summary>Gets the areas marked over the pages: every search match, the match in hand, and the sentence and word read aloud.</summary>
    [Reactive]
    public partial SheetMark[] PageMarks { get; private set; } = [];

    /// <summary>Gets the text selected on the pages.</summary>
    public TextSelection Selection { get; } = new();

    /// <summary>Gets the area the page view zooms to fill itself with, which the Zoom to Area tool sets.</summary>
    [Reactive]
    public partial SheetArea ShownArea { get; internal set; }

    /// <summary>Gets the drawing on the pages that is not finished: a box being dragged, ink being traced or corners clicked.</summary>
    public PageDrawingState Drawing { get; } = new();

    /// <summary>Gets what a drag with the main button does on the pages for the page and annotation tools chosen.</summary>
    [Reactive]
    public partial SheetPointerMode PagePointerMode { get; internal set; } = SheetPointerMode.Choose;

    /// <summary>Gets the entries of the right-click menu for the last point on the pages it was asked for.</summary>
    [Reactive]
    public partial MenuEntry[] PageMenu { get; private set; } = [];

    /// <summary>Gets the interaction that puts text on the clipboard.</summary>
    public Interaction<string, RxVoid> CopyTextInteraction { get; } = new();

    /// <summary>Gets or sets a value indicating whether the sidebar is shown.</summary>
    [Reactive]
    public partial bool SidebarVisible { get; set; }

    /// <summary>Gets or sets the sidebar panel.</summary>
    [Reactive(
        nameof(IsThumbnailsMode),
        nameof(IsOutlineMode),
        nameof(IsSearchMode),
        nameof(IsAnnotationsMode),
        nameof(IsAttachmentsMode),
        nameof(IsLayersMode),
        nameof(IsTagsMode),
        nameof(IsPartsMode),
        nameof(IsMediaMode))]
    public partial SidebarMode SidebarMode { get; set; }

    /// <summary>Gets or sets a value indicating whether the thumbnails panel is shown.</summary>
    public bool IsThumbnailsMode { get => SidebarMode == SidebarMode.Thumbnails; set => this.SetSidebarMode(value, SidebarMode.Thumbnails); }

    /// <summary>Gets or sets a value indicating whether the outline panel is shown.</summary>
    public bool IsOutlineMode { get => SidebarMode == SidebarMode.Outline; set => this.SetSidebarMode(value, SidebarMode.Outline); }

    /// <summary>Gets or sets a value indicating whether the search results panel is shown.</summary>
    public bool IsSearchMode { get => SidebarMode == SidebarMode.Search; set => this.SetSidebarMode(value, SidebarMode.Search); }

    /// <summary>Gets or sets a value indicating whether the annotations panel is shown.</summary>
    public bool IsAnnotationsMode { get => SidebarMode == SidebarMode.Annotations; set => this.SetSidebarMode(value, SidebarMode.Annotations); }

    /// <summary>Gets or sets a value indicating whether the attachments panel is shown.</summary>
    public bool IsAttachmentsMode { get => SidebarMode == SidebarMode.Attachments; set => this.SetSidebarMode(value, SidebarMode.Attachments); }

    /// <summary>Gets or sets a value indicating whether the layers panel is shown.</summary>
    public bool IsLayersMode { get => SidebarMode == SidebarMode.Layers; set => this.SetSidebarMode(value, SidebarMode.Layers); }

    /// <summary>Gets or sets a value indicating whether the tags panel is shown.</summary>
    public bool IsTagsMode { get => SidebarMode == SidebarMode.Tags; set => this.SetSidebarMode(value, SidebarMode.Tags); }

    /// <summary>Gets or sets a value indicating whether the parts and articles panel is shown.</summary>
    public bool IsPartsMode { get => SidebarMode == SidebarMode.Parts; set => this.SetSidebarMode(value, SidebarMode.Parts); }

    /// <summary>Gets or sets a value indicating whether the media panel is shown.</summary>
    public bool IsMediaMode { get => SidebarMode == SidebarMode.Media; set => this.SetSidebarMode(value, SidebarMode.Media); }

    /// <summary>Gets the name recorded as the author of new comments: the one chosen in Preferences, or empty for the user name.</summary>
    public string CommentAuthor => KeptServices.Settings.CommentAuthor;

    /// <summary>Gets a value indicating whether fonts that cannot be saved in a PDF are offered for typing.</summary>
    public bool ShowPreviewOnlyFonts => KeptServices.Settings.ShowPreviewOnlyFonts;

    /// <summary>
    /// Gets the parts of the tab that are made on first use and that a window waits for: those made already, then each as it is
    /// made. A window answers a part's questions from when the part exists, so showing a tab does not make it.
    /// </summary>
    public IObservable<object> MadeParts => _partMakes ??= new();

    /// <summary>Gets the notices about content that cannot be shown and about a repaired file.</summary>
    public TabNoticesViewModel Notices { get; }

    /// <summary>Gets the page tools: select text, hand, zoom to area, snapshot and auto-scroll.</summary>
    public PageToolsViewModel PageTools { get; } = new();

    /// <summary>Gets how another PDF is opened in a tab, at a zero-based page; set by the window.</summary>
    public Action<string, int>? OpenDocument { get; init; }

    /// <summary>Gets how the window splits or unsplits the view of this document; set by the window.</summary>
    public Action<DocumentTabViewModel>? ToggleSplitView { get; init; }

    /// <summary>Gets a value indicating whether this is the second view of a split, which leaves file watching and messages to the first.</summary>
    public bool IsSecondaryView { get; init; }

    /// <summary>Gets a value indicating whether the window shows this document split into two views.</summary>
    [Reactive]
    public partial bool IsSplitView { get; internal set; }

    /// <summary>Gets a value indicating whether the document has annotations or form entries that are not saved.</summary>
    [Reactive(nameof(TabHeader))]
    public partial bool HasUnsavedChanges { get; internal set; }

    /// <summary>Gets the outline.</summary>
    [Reactive(nameof(HasOutline))]
    public partial OutlineItemViewModel[] Outline { get; internal set; } = [];

    /// <summary>Gets a value indicating whether the document has an outline.</summary>
    public bool HasOutline => Outline.Length > 0;

    /// <summary>Gets or sets the selected outline entry; selecting one navigates to it.</summary>
    [Reactive]
    public partial OutlineItemViewModel? SelectedOutlineItem { get; set; }

    /// <summary>Gets or sets a message about the document that waits until dismissed, for example a failed save.</summary>
    public string? Notice
    {
        get => SaveNotice is { } outcome ? SaveText.Notice(outcome) : _localizedNotice.Value;
        set => SetNotice(LocalizedMessage.Literal(value));
    }

    /// <summary>Gets the interaction asking where to save a copy.</summary>
    public Interaction<string, string?> SaveAsInteraction { get; } = new();

    /// <summary>Gets a value indicating whether the file changed on disk and the user chose to be asked before reloading.</summary>
    [Reactive]
    public partial bool HasPendingReload { get; private set; }

    /// <summary>Gets the application services, for the parts of the tab that need settings or desktop services.</summary>
    public AppServices Services => KeptServices;

    /// <summary>Gets the annotation tools once they have been used, or <see langword="null"/> before.</summary>
    [Reactive]
    public partial AnnotationsViewModel? AnnotationsInUse { get; private set; }

    /// <summary>Gets the page management state once it has been used, or <see langword="null"/> before.</summary>
    [Reactive]
    public partial PageManagementViewModel? PagesInUse { get; private set; }

    /// <summary>Gets the text recognition state once it has been used, or <see langword="null"/> before.</summary>
    [Reactive]
    public partial TextRecognitionViewModel? TextRecognitionInUse { get; private set; }

    /// <summary>Gets the question about the smallest size to export.</summary>
    public Interaction<TextPrompt, string?> EmbeddedImageMinimumInteraction { get; } = new();

    /// <summary>Gets the chooser for the folder receiving the pictures.</summary>
    public Interaction<RxVoid, string?> EmbeddedImageFolderInteraction { get; } = new();

    /// <summary>Gets the interaction that shows the window of the document's details. It answers whether they were accepted.</summary>
    public Interaction<DocumentInfoViewModel, bool> DocumentInfoInteraction { get; } = new();

    /// <summary>Gets the interaction asking where to save an exported file; the input is the suggested name.</summary>
    public Interaction<string, string?> ExportInteraction { get; } = new();

    /// <summary>Gets the interaction asking which FDF or XFDF file to read a form's answers from.</summary>
    public Interaction<RxVoid, string?> ImportInteraction { get; } = new();

    /// <summary>Gets the interaction that selects local FDF or XFDF responses to combine.</summary>
    public Interaction<RxVoid, string[]> FormResponsesInteraction { get; } = new();

    /// <summary>Gets the dialog that shows the page's ink plates and coverage.</summary>
    public Interaction<InkProofViewModel, bool> InkProofInteraction { get; } = new();

    /// <summary>Gets the picture of the hover preview, or <see langword="null"/> until it is rendered.</summary>
    [Reactive]
    public partial ImagePixels? PreviewImage { get; private set; }

    /// <summary>Gets the page thumbnails.</summary>
    [Reactive]
    public partial ThumbnailItemViewModel[] Thumbnails { get; internal set; } = [];

    /// <summary>Gets or sets the selected thumbnail; selecting one scrolls to its page.</summary>
    [Reactive]
    public partial ThumbnailItemViewModel? SelectedThumbnail { get; set; }

    /// <summary>Gets the tiles of the page list, one per page.</summary>
    [Reactive]
    public partial IReadOnlyList<Tile> PageTiles { get; internal set; } = [];

    /// <summary>Gets or sets the page chosen in the page list, or -1.</summary>
    public int SelectedPageTile
    {
        get => SelectedThumbnail?.PageIndex ?? -1;
        set
        {
            if (value < 0 || value >= Thumbnails.Length)
            {
                return;
            }

            SelectedThumbnail = Thumbnails[value];
        }
    }

    /// <summary>Gets the document's sound and video.</summary>
    public DocumentMediaViewModel Media => _media ?? Loaded(Made(out _media, new(this), nameof(MediaIfMade)), static made => made.Refresh());

    /// <summary>Gets the films and sounds once they have been used, or <see langword="null"/> before. Reading it does not make them.</summary>
    public DocumentMediaViewModel? MediaIfMade => _media;

    /// <summary>Gets the document's parts and article threads.</summary>
    public DocumentPartsViewModel Parts => _parts ?? Loaded(Made(out _parts, Owned(new DocumentPartsViewModel(this)), nameof(PartsIfMade)), static made => made.Refresh());

    /// <summary>Gets the document's parts once they have been used, or <see langword="null"/> before. Reading it does not make them.</summary>
    public DocumentPartsViewModel? PartsIfMade => _parts;

    /// <summary>Gets the document's layers.</summary>
    public LayersViewModel Layers => _layers ?? Loaded(Made(out _layers, Owned(new LayersViewModel(this)), nameof(LayersIfMade)), static made => made.Refresh());

    /// <summary>Gets the document's layers once they have been used, or <see langword="null"/> before. Reading it does not make them.</summary>
    public LayersViewModel? LayersIfMade => _layers;

    /// <summary>Gets the document's tags and the edits to them.</summary>
    public TagsViewModel Tags => _tags ?? Made(out _tags, Owned(new TagsViewModel(this)), nameof(TagsIfMade));

    /// <summary>Gets the Tags panel after its first use.</summary>
    public TagsViewModel? TagsIfMade => _tags;

    /// <summary>Gets the rows of the side panel's lists, with the menu of the chosen one.</summary>
    public SidebarRowsViewModel SidebarRows => field ??= Owned(new SidebarRowsViewModel(this));

    /// <summary>Gets the colour separation details of the current page, for a preseparated document.</summary>
    public PageSeparationViewModel Separations => _separations ??= Owned(new PageSeparationViewModel(this));

    /// <summary>Gets the files embedded in the document.</summary>
    public AttachmentsViewModel Attachments => _attachments ??= new(this);

    /// <summary>Gets what happens as each page appears while presenting; made when the page view first shows the tab.</summary>
    public PagePresentationViewModel PagePresentation => _pagePresentation ??= Owned(new PagePresentationViewModel(this, KeptServices));

    /// <summary>Gets the bookmark editing state.</summary>
    public OutlineEditViewModel OutlineEditing => _outlineEditing ?? Made(out _outlineEditing, Owned(new OutlineEditViewModel(this)), nameof(OutlineEditingIfMade));

    /// <summary>Gets the bookmark editing state once it has been used, or <see langword="null"/> before. Reading it does not make it.</summary>
    public OutlineEditViewModel? OutlineEditingIfMade => _outlineEditing;

    /// <summary>Gets the annotation state.</summary>
    public AnnotationsViewModel Annotations => AnnotationsInUse ?? Announced(AnnotationsInUse = Owned(new AnnotationsViewModel(this)));

    /// <summary>Gets Edit mode: picking, moving, retyping and removing the objects a page is made of, on the page.</summary>
    public PageContentEditViewModel ContentEdit => _contentEdit ?? Made(out _contentEdit, Owned(new PageContentEditViewModel(this)), nameof(ContentEditIfMade));

    /// <summary>Gets the page content editing once it has been used, or <see langword="null"/> before. Reading it does not make it.</summary>
    public PageContentEditViewModel? ContentEditIfMade => _contentEdit;

    /// <summary>Gets the tools that add watermarks, headers, footers, page numbers, a background and a crop to the pages.</summary>
    public PageDecorationViewModel Decorations => _decorations ?? Made(out _decorations, Owned(new PageDecorationViewModel(this)), nameof(DecorationsIfMade));

    /// <summary>Gets the page decoration tools once they have been used, or <see langword="null"/> before. Reading it does not make them.</summary>
    public PageDecorationViewModel? DecorationsIfMade => _decorations;

    /// <summary>Gets the preparation of the form: adding, removing and changing fields.</summary>
    public FormDesignViewModel FormDesign => _formDesign ?? Made(out _formDesign, Owned(new FormDesignViewModel(this)), nameof(FormDesignIfMade));

    /// <summary>Gets the form design tools after their first use.</summary>
    public FormDesignViewModel? FormDesignIfMade => _formDesign;

    /// <summary>Gets the selection and undoable actions for the document's pages.</summary>
    public PageManagementViewModel Pages => PagesInUse ?? Announced(PagesInUse = Owned(new PageManagementViewModel(this)));

    /// <summary>Gets the layout aids for this tab.</summary>
    public PageGuidesViewModel Guides => _guides ?? Made(out _guides, new(this), nameof(GuidesIfMade));

    /// <summary>Gets the layout aids after the first use.</summary>
    public PageGuidesViewModel? GuidesIfMade => _guides;

    /// <summary>Gets the measuring tool.</summary>
    public MeasureViewModel Measure => _measure ?? Made(out _measure, Owned(new MeasureViewModel(this)), nameof(MeasureIfMade));

    /// <summary>Gets the measuring tool once it has been used, or <see langword="null"/> before. Reading it does not make it.</summary>
    public MeasureViewModel? MeasureIfMade => _measure;

    /// <summary>Gets the digital signature state.</summary>
    public SignaturesViewModel Signatures => _signatures ?? Loaded(Made(out _signatures, new(this, KeptServices), nameof(SignaturesIfMade)), static made => made.Refresh());

    /// <summary>Gets the digital signature state once it has been used, or <see langword="null"/> before. Reading it does not make it.</summary>
    public SignaturesViewModel? SignaturesIfMade => _signatures;

    /// <summary>Gets the number of digital signatures in the open document.</summary>
    [Reactive]
    public partial int SignatureCount { get; internal set; }

    /// <summary>Gets the tab's text recognition, created on first use.</summary>
    public TextRecognitionViewModel TextRecognition => TextRecognitionInUse ?? Announced(TextRecognitionInUse = Owned(new TextRecognitionViewModel(this, KeptServices)));

    /// <summary>Gets focus Mode, created when first used.</summary>
    public FocusModeViewModel FocusMode => _focusMode ?? Made(out _focusMode, Owned(new FocusModeViewModel(this, KeptServices)), nameof(FocusModeIfMade));

    /// <summary>Gets Focus Mode once it has been used, or <see langword="null"/> before. Reading it does not make it.</summary>
    public FocusModeViewModel? FocusModeIfMade => _focusMode;

    /// <summary>Gets the Read Aloud state, created when first used.</summary>
    public ReadAloudViewModel ReadAloud => _readAloud ?? Made(out _readAloud, Owned(new ReadAloudViewModel(this, KeptServices)), nameof(ReadAloudIfMade));

    /// <summary>Gets Read Aloud once it has been used, or <see langword="null"/> before. Reading it does not make it.</summary>
    public ReadAloudViewModel? ReadAloudIfMade => _readAloud;

    /// <summary>Gets the form filling state.</summary>
    public FormsViewModel Forms => _forms ?? Made(out _forms, Owned(new FormsViewModel(this)), nameof(FormsIfMade));

    /// <summary>Gets the form filling state, or <see langword="null"/> until a form is first used.</summary>
    public FormsViewModel? FormsIfMade => _forms;

    /// <summary>Gets the Fill &amp; Sign state.</summary>
    public FillAndSignViewModel FillAndSign => _fillAndSign ?? Made(out _fillAndSign, new(this, KeptServices), nameof(FillAndSignIfMade));

    /// <summary>Gets Fill and Sign once it has been used, or <see langword="null"/> before. Reading it does not make it.</summary>
    public FillAndSignViewModel? FillAndSignIfMade => _fillAndSign;

    /// <summary>Gets the commands that save a changed copy, such as an optimised, PDF/A, flattened or protected one.</summary>
    public TabCopyActionSet Copies => _copies ?? Made(out _copies, Owned(NewCopies()), nameof(CopiesIfMade));

    /// <summary>Gets the copy commands once they have been used, or <see langword="null"/> before. Reading it does not make them.</summary>
    public TabCopyActionSet? CopiesIfMade => _copies;

    /// <summary>Gets the links to other files: PDFs open in a tab, other files with the desktop's app after asking.</summary>
    public TabFileLinks Links => _links ?? Made(out _links, Owned(new TabFileLinks(this)), nameof(LinksIfMade));

    /// <summary>Gets the links to other files once they have been used, or <see langword="null"/> before. Reading it does not make them.</summary>
    public TabFileLinks? LinksIfMade => _links;

    /// <summary>Gets printing: the print preview, the desktop's print dialog and saving the printed pages as a PDF.</summary>
    public TabPrintingViewModel Printing => _printing ?? Made(out _printing, new(this), nameof(PrintingIfMade));

    /// <summary>Gets printing once it has been used, or <see langword="null"/> before. Reading it does not make it.</summary>
    public TabPrintingViewModel? PrintingIfMade => _printing;

    /// <summary>Gets the interaction that shows the find and replace window. It answers whether to go ahead.</summary>
    public Interaction<FindReplaceViewModel, bool> FindReplaceInteraction { get; } = new();

    /// <summary>Gets the dialog that compares the original and cleaned page.</summary>
    public Interaction<ScanCleanupViewModel, bool> ScanCleanupInteraction { get; } = new();

    /// <summary>Gets the text of the document's tab: its title, with a dot after it while it has changes that are not saved.</summary>
    public string TabHeader => HasUnsavedChanges ? Title + UnsavedMark : Title;

    /// <summary>Gets the words after the page number box, such as "of 40"; empty until the document is open.</summary>
    public string PageCountText => PageCount == 0 ? string.Empty : UiText.Format("of {0}", PageCount);

    /// <summary>Gets the pages as sheets for the page view, once the document is open; <see langword="null"/> before.</summary>
    [Reactive]
    public partial HyperPresentation.Controls.Sheets.ISheetSource? Sheets { get; internal set; }

    /// <summary>Gets how the page view sets out the pages.</summary>
    public SheetArrangement Arrangement => PageArrangements.Of(LayoutMode, ScrollMode);

    /// <summary>Gets the renderer whose threads and tile cache the page view draws from.</summary>
    public SheetRenderer SheetRenderer => KeptServices.RenderHub.Sheets;

    /// <summary>Gets the services.</summary>
    internal AppServices KeptServices { get; }

    /// <summary>Gets owns everything the tab holds: its subscriptions, its parts and its work, released in the order they were added.</summary>
    internal MultipleDisposable Subscriptions { get; } = [];

    /// <summary>Gets room for a page's comments while a click looks for one to pick, kept so clicks make no list.</summary>
    internal List<PageAnnotation> PickScratch { get; } = [];

    /// <summary>Gets or sets a value indicating whether the sidebar was shown before read mode put it away.</summary>
    internal bool SidebarBeforeReading { get; set; }

    /// <summary>Gets or sets a value indicating whether selecting an outline entry is part of an edit, so it must not move the reader.</summary>
    internal bool KeepingOutlineSelection { get; set; }

    /// <summary>Gets or sets the document's text in reading order, created on first use.</summary>
    internal TabReading? KeptReading { get; set; }

    /// <summary>Gets or sets how the tab looked before presenting.</summary>
    internal PresentationState BeforePresenting { get; set; }

    /// <summary>Gets the tint and sharpness a background tab keeps until it is selected.</summary>
    internal TabSettingsSlot PendingSettings { get; } = new();

    /// <summary>Gets how media plays on this computer.</summary>
    internal MediaPlaybackFactory MediaPlayback => KeptServices.MediaPlayback;

    /// <summary>Gets the document's text in reading order, which Read Aloud and Focus Mode share.</summary>
    internal TabReading Reading => KeptReading ??= new(this);

    /// <summary>Gets or sets the tick count when the tab was last left for another, or 0 when it is shown, was never shown or has let its idle memory go.</summary>
    internal long LeftAt { get; set; }

    /// <summary>Gets what follows changes other programs make to the open file.</summary>
    internal TabFileWatch FileWatch => field ??= new(KeptServices.FileWatches);

    /// <summary>Gets the media once made, or <see langword="null"/>.</summary>
    internal DocumentMediaViewModel? MediaInUse => _media;

    /// <summary>Gets the parts once made, or <see langword="null"/>.</summary>
    internal DocumentPartsViewModel? PartsInUse => _parts;

    /// <summary>Gets the signatures once made, or <see langword="null"/>.</summary>
    internal SignaturesViewModel? SignaturesInUse => _signatures;

    /// <summary>Gets the copies once made, or <see langword="null"/>.</summary>
    internal TabCopyActionSet? CopiesInUse => _copies;

    /// <summary>Gets the layers once made, or <see langword="null"/>.</summary>
    internal LayersViewModel? LayersInUse => _layers;

    /// <summary>Gets the tags once made, or <see langword="null"/>.</summary>
    internal TagsViewModel? TagsInUse => _tags;

    /// <summary>Gets the search once made, or <see langword="null"/>.</summary>
    internal SearchViewModel? SearchInUse => _search;

    /// <summary>Gets the name the document's exports start with: its file name without the extension.</summary>
    internal string ExportName => Path.GetFileNameWithoutExtension(FilePath) is { Length: > 0 } name ? name : UiText.Get("document");

    /// <summary>Gets a value indicating whether the page's own content is being edited.</summary>
    internal bool IsEditingContent => ContentEditIfMade?.IsEditing == true;

    /// <summary>Gets or sets the save report behind the currently visible save notice.</summary>
    internal DocumentSaveOutcome? SaveNotice { get; set; }

    /// <summary>Gets or sets the renderer of the page list's pictures, for the pages and tone shown now.</summary>
    internal PagePictureQueue? PagePictures { get; set; }

    /// <summary>Gets whether the tab is read, presented or shown in Focus Mode, which is what leaving the full view ends.</summary>
    private IObservable<bool> CanLeaveFullView =>
        this.WhenChanged(static t => t.FocusModeIfMade)
            .SwitchMap(static focus => focus is null ? Signal.Return(false) : focus.WhenChanged(static f => f.IsOn))
            .CombineLatest(
                this.WhenChanged(static t => t.IsPresenting, static t => t.IsReading, static (presenting, reading) => presenting || reading),
                static (focused, full) => focused || full);

    /// <summary>
    /// Gets a signal over the tab that many parts of the window follow each time the tab is shown. It is made and connected the
    /// first time it is asked for and shared after that, so showing the tab again follows one signal and does not subscribe
    /// to every property behind it again. The connection ends when the tab closes or has gone unshown for a while.
    /// </summary>
    /// <typeparam name="T">The type of the signal's values.</typeparam>
    /// <param name="key">What names the signal; the caller keeps one for each signal it makes.</param>
    /// <param name="make">Makes the signal from the tab, published or replayed as its followers need.</param>
    /// <returns>The shared signal.</returns>
    public IObservable<T> KeepSignal<T>(object key, Func<DocumentTabViewModel, ConnectableSignal<T>> make)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(make);
        _keptSignals ??= [];
        if (_keptSignals.TryGetValue(key, out var kept))
        {
            return (IObservable<T>)kept.Signal;
        }

        var shared = make(this);
        _keptSignals[key] = new(shared, shared.Connect());
        return shared;
    }

    /// <summary>
    /// Follows the changes of a part of the tab that is made on first use, from when the part is made. Nothing is followed, and
    /// the part is not made, while nothing has used it.
    /// </summary>
    /// <typeparam name="TPart">The part's type.</typeparam>
    /// <param name="changes">Gives the changes to follow from the part.</param>
    /// <returns>The changes.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<RxVoid> PartChanges<TPart>(Func<TPart, IObservable<RxVoid>> changes)
        where TPart : class =>
        MadeParts.OfType<TPart>().Take(1).SwitchMap(changes);

    /// <summary>Opens the document with cancellable I/O and loads its structure on the UI thread.</summary>
    /// <returns>A cold signal that completes when the document is ready; unsubscribing cancels the open and first-page work.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<RxVoid> EnsureLoaded() => IsLoaded && Source.IsOpen ? Signal.Return(RxVoid.Default) : this.Load();

    /// <summary>Gets the open document, opening it if needed.</summary>
    /// <returns>The document, or <see langword="null"/> when it cannot be opened.</returns>
    public IDocument? TryGetDocument()
    {
        if (!Source.IsOpen)
        {
            return null;
        }

        try
        {
            return NeedsPassword || NeedsCertificate || ErrorMessage is not null ? null : Source.Acquire();
        }
        catch (DocumentOpenException)
        {
            return null;
        }
    }

    /// <summary>Gets the document's pages in reading order, for reading aloud and Focus Mode.</summary>
    /// <returns>The reading order, or <see langword="null"/> when the document cannot describe its layout.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ReadingDocument? GetReadingDocument() => Reading.Get();

    /// <summary>Forgets the worked out reading order after the page text changed, for example once text is recognised.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void InvalidateReading() => KeptReading?.Invalidate();

    /// <summary>Called by the canvas as the view scrolls.</summary>
    /// <param name="position">The position at the top of the viewport.</param>
    /// <param name="currentPage">The page in the middle of the viewport.</param>
    public void ReportPosition(DocumentPosition position, int currentPage)
    {
        Position = position;
        CurrentPageIndex = currentPage;
    }

    /// <summary>Called by the canvas when a fit mode resolves to a zoom factor.</summary>
    /// <param name="zoom">The zoom.</param>
    public void ReportZoom(double zoom) => Zoom = zoom;

    /// <summary>Sets an explicit zoom, leaving fit modes.</summary>
    /// <param name="zoom">The zoom factor.</param>
    public void SetZoom(double zoom)
    {
        ZoomMode = ZoomMode.Free;
        Zoom = ZoomCalculator.Clamp(zoom);
    }

    /// <summary>Gets the display label of a page, preferring the document's own page labels.</summary>
    /// <param name="pageIndex">The page.</param>
    /// <returns>The label.</returns>
    public string GetPageDisplay(int pageIndex) =>
        pageIndex >= 0 && pageIndex < Thumbnails.Length ? Thumbnails[pageIndex].Label : (pageIndex + 1).ToString(CultureInfo.CurrentCulture);

    /// <summary>
    /// Saves the document. The new file is written next to the old one and then moved over it, so a failure never
    /// leaves a half written file behind.
    /// </summary>
    /// <param name="path">Where to save.</param>
    /// <returns><see langword="true"/> when saved.</returns>
    public bool Save(string path)
    {
        if (DocumentFeature<IAnnotationEditor>.Get(TryGetDocument()) is not { } editor)
        {
            return false;
        }

        return this.ApplySaveOutcome(DocumentSave.Save(editor, Source, path));
    }

    /// <summary>Closes the native document while the tab is in the background; it reopens on demand.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Unload() => RenderHub.RemoveDocumentTiles(TileId);

    /// <summary>Reloads the document from disk, keeping the current page.</summary>
    /// <returns>A signal that completes once the selected tab has loaded again; a tab that is not selected loads when it is.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<RxVoid> Reload() => ReadFileAgain();

    /// <inheritdoc/>
    public void Dispose()
    {
        Subscriptions.Dispose();
        _previewPictures?.Dispose();
        ReleaseKeptSignals();
        _media?.Dispose();
    }

    /// <summary>Sets the displayed PreviewCaption while retaining its resource identity.</summary>
    /// <param name="message">The message.</param>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public void SetPreviewCaption(LocalizedMessage message) => this.RaiseAndSetIfChanged(ref _localizedPreviewCaption, message, nameof(PreviewCaption));

    /// <summary>Sets the displayed ErrorMessage while retaining its resource identity.</summary>
    /// <param name="message">The message.</param>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public void SetErrorMessage(LocalizedMessage message) => this.RaiseAndSetIfChanged(ref _localizedErrorMessage, message, nameof(ErrorMessage));

    /// <summary>Sets the displayed CertificateError while retaining its resource identity.</summary>
    /// <param name="message">The message.</param>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public void SetCertificateError(LocalizedMessage message) => this.RaiseAndSetIfChanged(ref _localizedCertificateError, message, nameof(CertificateError));

    /// <summary>Sets the displayed Notice while retaining its resource identity.</summary>
    /// <param name="message">The message.</param>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public void SetNotice(LocalizedMessage message)
    {
        SaveNotice = null;
        _ = this.RaiseAndSetIfChanged(ref _localizedNotice, message, nameof(Notice));
    }

    /// <summary>
    /// Gets the hover preview ready: the page the tab is on, its picture and its caption. A tab whose document has not been read yet,
    /// as after a restart, has neither, and its preview gives the document's name alone.
    /// </summary>
    public void PreparePreview()
    {
        EndPreview();
        if (CurrentPageIndex >= Thumbnails.Length)
        {
            return;
        }

        var page = CurrentPageIndex;
        var tone = PageTone;
        PreviewPageIndex = page;
        PreviewCaption = UiText.Format("Page {0} of {1}", page + 1, Thumbnails.Length);
        _previewPictures = new(
            Thumbnails,
            asked => TryGetDocument() is { } document ? PagePictureRender.Render(document, asked, tone, SelectedWorkToken) : null,
            tiles => PreviewImage = tiles[page].Image);
    }

    /// <summary>Lets the hover preview's picture go.</summary>
    public void EndPreview()
    {
        _previewPictures?.Dispose();
        _previewPictures = null;
        PreviewImage = null;
        PreviewCaption = string.Empty;
    }

    /// <summary>Tells the pages that a page's content was changed, so its tiles are drawn again.</summary>
    /// <param name="pageIndex">The page changed.</param>
    internal void ReportPageChange(int pageIndex) => LastPageChange = LastPageChange.Next(pageIndex);

    /// <summary>Reloads a changed file, or offers to, depending on the user's choice. Unsaved edits are never discarded silently.</summary>
    internal void CheckChangedFile()
    {
        var response = FileWatch.Check(FilePath, KeptServices.Settings.FileChangeAction, Source.HasUnsavedChanges);
        if (response == FileChangeResponse.Ask)
        {
            HasPendingReload = true;
        }
        else if (response == FileChangeResponse.Reload)
        {
            Subscriptions.Add(Reload().SubscribeSafe(static _ => { }, ErrorTrace.Write));
        }
    }

    /// <summary>Brings the annotation or layer list up to date when its panel is shown.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void ShowSidebarPane() => TabSidebarPane.Show(this);

    /// <summary>Makes the page marks again from the search, the words read aloud and the selected text.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void RefreshPageMarks() => PageMarks = PageMarkLists.Build(_search, _readAloud, Selection, TryGetDocument(), Drawing);

    /// <summary>Ends the shared signals kept for the tab. They are made again the next time the tab is shown.</summary>
    internal void ReleaseKeptSignals()
    {
        if (_keptSignals is not { } kept)
        {
            return;
        }

        _keptSignals = null;
        foreach (var signal in kept.Values)
        {
            signal.Connection.Dispose();
        }
    }

    /// <summary>Ends the selected tab's work: searching stops and queued rendering is dropped.</summary>
    internal void EndSelectedWork()
    {
        SelectedWorkToken = CancellationToken.None;
        _search?.CancelForTabSwitch();
        RenderHub.Scheduler.Invalidate(TileId);
    }

    /// <summary>Reloads the document from disk, keeping the current page.</summary>
    /// <returns>A signal that completes once the selected tab has loaded again; a tab that is not selected loads when it is.</returns>
    private IObservable<RxVoid> ReadFileAgain()
    {
        HasPendingReload = false;
        var page = CurrentPageIndex;
        if (_copies?.CloseWindows() == true)
        {
            SetNotice(LocalizedMessage.Get(UiText, "The file changed on disk and was reloaded, so the window for saving a copy was closed."));
        }

        TabTiles.DropBoth(RenderHub, Source.Id);
        Source.Reload();
        KeptReading?.Reset();
        IsLoaded = false;
        LayoutVersion++;
        return IsSelected
            ? EnsureLoaded().Select(_ => this.ShowReloaded(page)).Catch<RxVoid, OperationCanceledException>(static _ => Signal.Return(RxVoid.Default))
            : Signal.Return(RxVoid.Default);
    }

    /// <summary>Starts the selected tab's work: its token, a search the switch interrupted, and opening the document.</summary>
    /// <returns>The work, which ends when disposed.</returns>
    private SelectedWork StartSelectedWork()
    {
        // Settings a background tab kept reach its document before its first draw.
        if (PendingSettings.TryTake(out var pending))
        {
            this.ApplyFormHighlight(pending.Highlight);
            this.ApplyRenderSharpness(pending.Sharpness);
        }

        var work = new SelectedWork(this);
        SelectedWorkToken = work.Token;
        _search?.ResumeAfterTabSwitch();
        return work;
    }

    /// <summary>Asks where to save a copy and saves it there.</summary>
    /// <returns>A signal that ends once the copy is saved or the choice was given up.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> SaveAs() => this.AskAndSave().Select(static _ => RxVoid.Default);

    /// <summary>Zooms in one step.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ZoomIn() => SetZoom(ZoomCalculator.ZoomIn(Zoom));

    /// <summary>Zooms out one step.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ZoomOut() => SetZoom(ZoomCalculator.ZoomOut(Zoom));

    /// <summary>Resets the zoom to 100%.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ZoomReset() => SetZoom(1);

    /// <summary>Takes the page the reader scrolled to, so the page number and everything that follows it keep up.</summary>
    /// <param name="pageIndex">The page in the middle of the view.</param>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ReportScrolledPage(int pageIndex) => CurrentPageIndex = Math.Clamp(pageIndex, 0, Math.Max(0, PageCount - 1));

    /// <summary>Takes a zoom the reader made by hand, which lets go of fitting the width or the page.</summary>
    /// <param name="zoom">The zoom.</param>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ReportUserZoom(double zoom) => SetZoom(zoom);

    /// <summary>Fits the page width to the window.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void FitWidth() => ZoomMode = ZoomMode.FitWidth;

    /// <summary>Fits the whole page to the window.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void FitPage() => ZoomMode = ZoomMode.FitPage;

    /// <summary>Switches between continuous scrolling and one page or spread at a time.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void TogglePageByPage() => IsPageByPage = !IsPageByPage;

    /// <summary>Rotates the pages anti-clockwise.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void RotateLeft() => Rotation = Rotation.CounterClockwise;

    /// <summary>Rotates the pages clockwise.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void RotateRight() => Rotation = Rotation.Clockwise;

    /// <summary>Goes to the next page, or the next pair of pages when two are shown side by side.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void NextPage() => this.ShowPage(PageRows.GetNextPage(CurrentPageIndex, PageCount, LayoutMode, ScrollMode));

    /// <summary>Goes to the previous page, or the previous pair of pages when two are shown side by side.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void PreviousPage() => this.ShowPage(PageRows.GetPreviousPage(CurrentPageIndex, LayoutMode, ScrollMode));

    /// <summary>Goes to the first page.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void FirstPage() => this.GoToPage(0);

    /// <summary>Goes to the last page.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void LastPage() => this.GoToPage(PageCount - 1);

    /// <summary>Shows or hides the sidebar.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ToggleSidebar() => SidebarVisible = !SidebarVisible;

    /// <summary>Opens the find bar.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Find() => Search.Open();

    /// <summary>Hides the "file changed" bar without reloading.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void DismissReload() => HasPendingReload = false;

    /// <summary>Saves the document over its own file; a picture opened as a document is never overwritten, so it asks where to save a PDF.</summary>
    /// <returns>A signal giving whether the file was saved.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<bool> Save() => PictureFiles.IsPictureFile(FilePath) ? this.AskAndSave() : this.SaveTo(FilePath);

    /// <summary>Turns caret navigation on or off.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ToggleCaretMode() => IsCaretMode = !IsCaretMode;

    /// <summary>Starts or ends presenting.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Present() => this.SetPresenting(!IsPresenting);

    /// <summary>Turns read mode on or off.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ReadMode() => this.SetReading(!IsReading);

    /// <summary>Ends presenting.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void StopPresenting() => this.SetPresenting(false);

    /// <summary>Dismisses the <see cref="Notice"/>.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void DismissNotice() => Notice = null;

    /// <summary>Rebuilds the zoom label when the rounded percent of the zoom changed.</summary>
    /// <param name="zoom">The zoom factor.</param>
    private void ShowZoomText(double zoom)
    {
        if (ZoomLabel.TryChange(zoom, ref _zoomPercent, out var text))
        {
            ZoomText = text;
        }
    }

    /// <summary>Drops the tiles a page change made stale, so they are drawn again, and notes whether the document now has unsaved changes.</summary>
    /// <param name="change">The change.</param>
    private void DropChangedTiles(PageChange change)
    {
        TabTiles.DropChanged(RenderHub, Source.Id, change.PageIndex);
        HasUnsavedChanges = Source.HasUnsavedChanges;
    }

    /// <summary>Returns to where the reader was before the last jump, like a web browser's Back.</summary>
    [ReactiveCommand(CanExecute = nameof(_canGoBack))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void GoBack() => StepBack();

    /// <summary>Returns to where the reader was before the last jump, like a web browser's Back.</summary>
    private void StepBack()
    {
        if (History.TryGoBack(Position, out var target))
        {
            Destination = Destination.Next(target.PageIndex, null, target.OffsetFraction);
        }

        this.UpdateHistoryState();
    }

    /// <summary>Returns to where the reader was before going back.</summary>
    [ReactiveCommand(CanExecute = nameof(_canGoForward))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void GoForward() => StepForward();

    /// <summary>Returns to where the reader was before going back.</summary>
    private void StepForward()
    {
        if (History.TryGoForward(Position, out var target))
        {
            Destination = Destination.Next(target.PageIndex, null, target.OffsetFraction);
        }

        this.UpdateHistoryState();
    }

    /// <summary>Jumps to the page typed in the page box, accepting page labels or numbers.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void GoToPageEntry() => GoToTypedPage();

    /// <summary>Jumps to the page typed in the page box, accepting page labels or numbers.</summary>
    private void GoToTypedPage()
    {
        var entry = PageEntry.Trim();
        for (var i = 0; i < Thumbnails.Length; i++)
        {
            if (!string.Equals(Thumbnails[i].Label, entry, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            this.GoToPage(i);
            return;
        }

        if (int.TryParse(entry, NumberStyles.Integer, CultureInfo.CurrentCulture, out var number))
        {
            this.GoToPage(number - 1);
        }
        else
        {
            PageEntry = GetPageDisplay(CurrentPageIndex);
        }
    }

    /// <summary>Retries opening with the typed password.</summary>
    /// <returns>A signal that ends once the open attempt is over.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> SubmitPassword() => OpenWithPassword();

    /// <summary>Retries opening with the typed password.</summary>
    /// <returns>A signal that ends once the open attempt is over.</returns>
    private IObservable<RxVoid> OpenWithPassword()
    {
        Source.Password = PasswordEntry;
        PasswordEntry = string.Empty;
        NeedsPassword = false;
        return EnsureLoaded().Catch<RxVoid, OperationCanceledException>(static _ => Signal.Return(RxVoid.Default));
    }

    /// <summary>Chooses a certificate file through the desktop picker.</summary>
    /// <returns>A signal that ends once the picker is closed.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> BrowseCertificate() => DocumentCertificateBrowsing.Browse(this);

    /// <summary>Retries opening with the selected recipient certificate.</summary>
    /// <returns>A signal that ends once the open attempt is over.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> SubmitCertificate() => OpenWithCertificate();

    /// <summary>Retries opening with the selected recipient certificate.</summary>
    /// <returns>A signal that ends once the open attempt is over.</returns>
    private IObservable<RxVoid> OpenWithCertificate()
    {
        if (string.IsNullOrWhiteSpace(CertificatePathEntry))
        {
            SetCertificateError(LocalizedMessage.Get(UiText, "Choose a certificate file first."));
            return Signal.Return(RxVoid.Default);
        }

        Source.UseCertificate(CertificatePathEntry, CertificatePasswordEntry);
        CertificatePasswordEntry = string.Empty;
        SetCertificateError(LocalizedMessage.Literal(null));
        NeedsCertificate = false;
        return EnsureLoaded().Catch<RxVoid, OperationCanceledException>(static _ => Signal.Return(RxVoid.Default));
    }

    /// <summary>Sets the zoom from a percentage such as "150".</summary>
    /// <param name="text">The percentage.</param>
    [ReactiveCommand]
    private void SetZoom(string text)
    {
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var percent) && percent > 0)
        {
            SetZoom(percent / Percent);
        }
    }

    /// <summary>Sets the layout from a <see cref="PageLayoutMode"/> name.</summary>
    /// <param name="text">The name.</param>
    [ReactiveCommand]
    private void SetLayout(string text)
    {
        if (Enum.TryParse<PageLayoutMode>(text, out var mode))
        {
            LayoutMode = mode;
        }
    }

    /// <summary>Sets the scroll mode from a <see cref="ScrollMode"/> name.</summary>
    /// <param name="text">The name.</param>
    [ReactiveCommand]
    private void SetScrollMode(string text)
    {
        if (Enum.TryParse<ScrollMode>(text, out var mode))
        {
            ScrollMode = mode;
        }
    }

    /// <summary>Closes the windows that save a copy, when any were opened.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void CloseCopyWindows() => _ = _copies?.CloseWindows();

    /// <summary>Hands a part made on first use to the tab, which releases it when the tab closes.</summary>
    /// <typeparam name="TPart">The part's type.</typeparam>
    /// <param name="part">The new part.</param>
    /// <returns>The same part.</returns>
    private TPart Owned<TPart>(TPart part)

        where TPart : IDisposable
    {
        Subscriptions.Add(part);
        return part;
    }

    /// <summary>
    /// Makes the commands that save a changed copy. Opening a document refreshes them only once they exist, so commands made
    /// after the document opened are told here what its engine supports.
    /// </summary>
    /// <returns>The commands.</returns>
    private TabCopyActionSet NewCopies()
    {
        var copies = new TabCopyActionSet(this);
        if (IsLoaded && TryGetDocument() is { } document)
        {
            copies.Refresh(document);
        }

        return copies;
    }

    /// <summary>
    /// Brings a part made on first use up to date with the open document. Opening a document refreshes a part only once it
    /// exists, so a part made after the document opened is refreshed here.
    /// </summary>
    /// <typeparam name="TPart">The part's type.</typeparam>
    /// <param name="part">The new part, already kept in its field.</param>
    /// <param name="refresh">Reads the document into the part.</param>
    /// <returns>The same part.</returns>
    private TPart Loaded<TPart>(TPart part, Action<TPart> refresh)
    {
        if (IsLoaded)
        {
            refresh(part);
        }

        return part;
    }

    /// <summary>Tells whatever waits for a part made on first use that it has been made.</summary>
    /// <typeparam name="TPart">The part's type.</typeparam>
    /// <param name="part">The new part, already kept in its field.</param>
    /// <returns>The same part.</returns>
    private TPart Announced<TPart>(TPart part)
        where TPart : class
    {
        (_partMakes ??= new()).OnNext(part);
        return part;
    }

    /// <summary>Keeps a part made on first use in its field and tells whatever waits for it.</summary>
    /// <typeparam name="TPart">The part's type.</typeparam>
    /// <param name="slot">The field that holds the part, set before anything is told so a reader that asks again gets this part.</param>
    /// <param name="part">The new part.</param>
    /// <param name="madeName">The property that reads the part without making it, raised so a binding waiting on it moves to the part.</param>
    /// <returns>The same part.</returns>
    private TPart Made<TPart>(out TPart? slot, TPart part, string madeName)
        where TPart : class
    {
        slot = part;
        (_partMakes ??= new()).OnNext(part);
        this.RaisePropertyChanged(madeName);
        return part;
    }

    /// <summary>Reads the pages again after each edit page management makes to the page order and geometry.</summary>
    /// <returns>The subscription.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IDisposable FollowPageStructure() =>
        this.WhenChanged(static vm => vm.PagesInUse).KeepNotNull()
            .SwitchMap(static pages => pages.WhenChanged(static p => p.StructureVersion).Skip(1))
            .SubscribeSafe(_ => this.RereadPageStructure(), ErrorTrace.Write);

    /// <summary>
    /// Makes the page marks again each time the search's highlights or the words read aloud change. Each part is followed from
    /// when it is first used, so an unused tab makes neither.
    /// </summary>
    /// <returns>The subscription.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IDisposable FollowPageMarks() =>
        Signal.Merge(
            PartChanges<SearchViewModel>(static search => search.WhenChanged(static s => s.HighlightVersion).AsSignal()),
            PartChanges<ReadAloudViewModel>(static aloud => Signal.Merge(
                aloud.WhenChanged(static a => a.SpokenBounds).AsSignal(),
                aloud.WhenChanged(static a => a.SpokenWordBounds).AsSignal())))
        .SubscribeSafe(_ => RefreshPageMarks(), ErrorTrace.Write);

    /// <summary>Lets go of the tab's tiles. Putting the second view away leaves the first view's tiles alone; closing the document drops both views'.</summary>
    private void ReleaseTiles()
    {
        RenderHub.Scheduler.Invalidate(TileId);
        RenderHub.RemoveDocumentTiles(TileId);
        if (!IsSecondaryView)
        {
            TabTiles.DropBoth(RenderHub, Source.Id);
        }

        _ = CanvasClient.Advance();
        _ = ThumbnailClient.Advance();
    }

    /// <summary>Splits the view in two, or puts the second view away.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void SplitView() => ToggleSplitView?.Invoke(this);

    /// <summary>Writes an FDF file that can be imported into another copy of this PDF.</summary>
    /// <returns>A signal that completes when the choice or export ends.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> ExportCommentData() => this.ExportCommentDataCore(FormDataFormat.Fdf, "-comments.fdf");

    /// <summary>Writes an XFDF file that can be imported into another copy of this PDF.</summary>
    /// <returns>A signal that completes when the choice or export ends.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> ExportCommentDataAsXfdf() => this.ExportCommentDataCore(FormDataFormat.Xfdf, "-comments.xfdf");

    /// <summary>Adds comments and replies from a local FDF or XFDF file.</summary>
    /// <returns>A signal that completes when the choice or import ends.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> ImportCommentData() => this.ChooseCommentData();

    /// <summary>Asks what to export and saves the embedded picture files.</summary>
    /// <returns>A signal ending with the export or cancellation.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> ExportEmbeddedImages() => this.ChooseEmbeddedImages();

    /// <summary>Combines the chosen form responses into a local CSV file.</summary>
    /// <returns>A signal that completes when the choice or export ends.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> ExportFormResponses() => this.ChooseFormResponses();

    /// <summary>Shows the document's title, author, subject and keywords to change, then writes them as one step that can be undone.</summary>
    /// <returns>A signal that ends once the details are written or the window is closed.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> EditDocumentInfo() => this.AskDocumentInfo();

    /// <summary>Asks where to save the form's answers, then writes them as FDF or XFDF.</summary>
    /// <param name="format">The kind of file.</param>
    /// <returns>A signal that ends once the file is written or the choice is given up.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> ExportFormData(FormDataFormat format) => this.ChooseFormDataFile(format);

    /// <summary>Asks which FDF or XFDF file to read, then fills the form with its answers as one step that can be undone.</summary>
    /// <returns>A signal that ends once the answers are in or the choice is given up.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> ImportFormData() => this.ChooseFormAnswers();

    /// <summary>Asks where to save the document's text, then writes every page's text as plain text, Markdown or HTML.</summary>
    /// <param name="format">The kind of file.</param>
    /// <returns>A signal that ends once the file is written or the choice is given up.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> ExportText(DocumentTextFormat format) => this.ChooseTextFile(format);

    /// <summary>Opens the page ink preview.</summary>
    /// <returns>A signal ending when the preview is dismissed.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> PreviewPageInks() => this.ShowInkProof();

    /// <summary>Takes back the last change: to the page's own content while it is edited, and to the marks otherwise.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Undo() => SelectionKeyMixins.RunForKey(IsEditingContent ? Pages.UndoCommand : Annotations.UndoCommand);

    /// <summary>Makes the last change taken back again.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Redo() => SelectionKeyMixins.RunForKey(IsEditingContent ? Pages.RedoCommand : Annotations.RedoCommand);

    /// <summary>Ends a presentation or reading mode, whose bars are hidden, or else Focus Mode.</summary>
    [ReactiveCommand(CanExecute = nameof(CanLeaveFullView))]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void LeaveFullView() => this.EndFullView();

    /// <summary>Removes the picked mark or page object, or else the chosen bookmark, tag or pages of the side panel.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void RemoveSelection() => this.RemovePicked();

    /// <summary>Renames the chosen bookmark.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void RenameSelection() => SelectionKeyMixins.RunForKey(SidebarVisible && SidebarMode == SidebarMode.Outline ? OutlineEditing.RenameCommand : null);

    /// <summary>Moves the chosen bookmark, tag or page one place up.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void MoveSelectionUp() => this.MovePickedUp();

    /// <summary>Moves the chosen bookmark, tag or page one place down.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void MoveSelectionDown() => this.MovePickedDown();

    /// <summary>Puts the chosen bookmark or tag inside the one above it.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void NestSelection() => this.NestPicked();

    /// <summary>Brings the chosen bookmark or tag out of the one it is inside.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void UnnestSelection() => this.UnnestPicked();

    /// <inheritdoc/>
    void ILocalisationChildren.Refresh(HashSet<object> visited)
    {
        this.RaisePropertyChanged(nameof(PreviewCaption));
        this.RaisePropertyChanged(nameof(PageCountText));
        this.RaisePropertyChanged(nameof(ErrorMessage));
        this.RaisePropertyChanged(nameof(CertificateError));
        this.RaisePropertyChanged(nameof(Notice));
        LocalisationRefresh.RefreshCore(KeptServices, visited);
        LocalisationRefresh.RefreshCore(FileWatch, visited);
        LocalisationRefresh.RefreshCore(_copies, visited);
        LocalisationRefresh.RefreshCore(_links, visited);
        LocalisationRefresh.RefreshCore(_readAloud, visited);
        LocalisationRefresh.RefreshCore(_focusMode, visited);
        LocalisationRefresh.RefreshCore(_layers, visited);
        LocalisationRefresh.RefreshCore(_tags, visited);
        LocalisationRefresh.RefreshCore(_separations, visited);
        LocalisationRefresh.RefreshCore(_measure, visited);
        LocalisationRefresh.RefreshCore(AnnotationsInUse, visited);
        LocalisationRefresh.RefreshCore(_outlineEditing, visited);
        LocalisationRefresh.RefreshCore(KeptReading, visited);
        LocalisationRefresh.RefreshCore(_search, visited);
        LocalisationRefresh.RefreshCore(_media, visited);
        LocalisationRefresh.RefreshCore(_parts, visited);
        LocalisationRefresh.RefreshCore(_attachments, visited);
        LocalisationRefresh.RefreshCore(_pagePresentation, visited);
        LocalisationRefresh.RefreshCore(_signatures, visited);
        LocalisationRefresh.RefreshCore(_forms, visited);
        LocalisationRefresh.RefreshCore(_fillAndSign, visited);
        LocalisationRefresh.RefreshCore(_printing, visited);
        LocalisationRefresh.RefreshCore(Notices, visited);
        LocalisationRefresh.RefreshCore(TextRecognitionInUse, visited);
        LocalisationRefresh.RefreshCore(Outline, visited);
        LocalisationRefresh.RefreshCore(PagesInUse, visited);
        LocalisationRefresh.RefreshCore(PageTools, visited);
    }

    /// <summary>
    /// Asks what words to find on the pages and what to put in their place, then replaces every one in the pages' own text. Each
    /// change can be undone. Words split across two pieces of text on the page are not found.
    /// </summary>
    /// <returns>A signal that ends once the words are replaced or the window is closed.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> FindAndReplace() => this.AskReplacement();

    /// <summary>Prepares the current page for scan cleanup.</summary>
    /// <returns>A signal ending with the review or save.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> CleanScannedPage() => this.ReviewScannedPage();

    /// <summary>Turns Focus Mode on or off.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ToggleFocusMode() => DoneSignal.Instance.InvokeCommand(FocusMode.ToggleCommand).Dispose();

    /// <summary>Starts or ends marking the pages.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ToggleAnnotating() => SelectionKeyMixins.RunForKey(AnnotationsInUse is { IsAnnotating: true } marks ? marks.DoneCommand : Annotations.StartCommand);

    /// <summary>Starts or ends Fill and Sign.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ToggleFillAndSign() => DoneSignal.Instance.InvokeCommand(FillAndSign.ToggleCommand).Dispose();

    /// <summary>Starts or ends editing the page's own content.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ToggleContentEditing() => DoneSignal.Instance.InvokeCommand(ContentEdit.ToggleEditingCommand).Dispose();

    /// <summary>Goes where a link or a bookmark points.</summary>
    /// <param name="target">The place.</param>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void FollowLink(LinkTarget target) => this.Navigate(target);

    /// <summary>
    /// Acts on a click on a page: an annotation tool places what it makes or adds a polygon corner there, and otherwise the link
    /// under the click is followed, if there is one.
    /// </summary>
    /// <param name="point">The point clicked, in page units from the page's top left corner.</param>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ClickPage(SheetPoint point) => this.PressPage(point);

    /// <summary>
    /// Acts on a drag over the pages for the tool chosen. An annotation tool draws with it. Otherwise the Select Text tool selects
    /// the text it covers, and the Zoom to Area and Snapshot tools outline the box it covers, then zoom to it or save it as a
    /// picture when the button is let go.
    /// </summary>
    /// <param name="span">The span dragged.</param>
    /// <returns>A signal that ends once the drag is acted on.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> ChooseOnPages(SheetSpan span) => this.TakeSpan(span);

    /// <summary>Puts the selected text on the clipboard.</summary>
    /// <returns>A signal that ends once the text is copied, or at once when nothing is selected.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> CopySelection()
    {
        var text = Selection.GetText(TryGetDocument());
        return text.Length == 0 ? DoneSignal.Instance : CopyText(text);
    }

    /// <summary>Fills the page menu for what is under the point a right click or the Menu key asks for, before the menu opens.</summary>
    /// <param name="point">The point, in page units from the page's top left corner, or on no page.</param>
    [ReactiveCommand]
    private void PreparePageMenu(SheetPoint point) =>
        PageMenu = PointMenus.At(this, point.Sheet, new((float)point.X, (float)point.Y), CopyTextCommand);

    /// <summary>Puts text on the clipboard, such as a link's address.</summary>
    /// <param name="text">The text.</param>
    /// <returns>A signal that ends once the text is copied.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> CopyText(string text) => CopyTextInteraction.Handle(text).ToSignal().Select(static _ => RxVoid.Default);

    /// <summary>Starts or stops organising the pages. Starting shows the pages in the side panel, where they are chosen.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ToggleOrganisePages() => this.SwitchOrganising();

    /// <summary>Prints the document.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Print() => DoneSignal.Instance.InvokeCommand(Printing.PrintCommand).Dispose();

    /// <summary>Opens or closes Read Aloud.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ToggleReadAloud() => DoneSignal.Instance.InvokeCommand(ReadAloud.ToggleCommand).Dispose();
}
