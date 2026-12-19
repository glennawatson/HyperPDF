// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using HyperPdf.Core;
using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPdf.Core.Text;
using HyperPdfLibrary.Forms.Detection;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.Primitives.Signals;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Markup;

/// <summary>
/// Annotation state for one tab: the active tool, colour, line width and text size, the sidebar list, undo and redo,
/// and the edits themselves. Edits go straight to the document; the page's tiles are dropped so it redraws.
/// </summary>
[DebuggerDisplay("AnnotationsViewModel: {Tool}, {Items.Count} annotations")]
public sealed partial class AnnotationsViewModel : ReactiveObject, IDisposable, ILocalisationChildren
{
    /// <summary>The width of the highlighter pen, in points.</summary>
    public static readonly float HighlighterWidth = 14;

    /// <summary>How far outside an annotation a click still picks it, in points.</summary>
    internal const float HitTolerance = 3;

    /// <summary>The type filter that shows every type.</summary>
    internal const int AllTypes = 0;

    /// <summary>The type filter for highlights and other text marks.</summary>
    internal const int TextMarksType = 1;

    /// <summary>The type filter for notes.</summary>
    internal const int NotesType = 2;

    /// <summary>The type filter for drawings, lines and shapes.</summary>
    internal const int DrawingsType = 3;

    /// <summary>The type filter for text boxes and callouts.</summary>
    internal const int TextType = 4;

    /// <summary>The type filter for stamps and signatures.</summary>
    internal const int StampsType = 5;

    /// <summary>The space kept between a box's edge and its text, in points.</summary>
    internal const float BoxPadding = 2;

    /// <summary>Halves a length.</summary>
    internal const float Half = 0.5F;

    /// <summary>The reply prompt's title, label and button resource key.</summary>
    private const string ReplyKey = "Reply";

    /// <summary>The thin line width in points.</summary>
    private const float ThinLine = 1;

    /// <summary>The medium line width in points, the default.</summary>
    private const float MediumLine = 2;

    /// <summary>The thick line width in points.</summary>
    private const float ThickLine = 4;

    /// <summary>The small text size in points.</summary>
    private const float SmallText = 10;

    /// <summary>The medium text size in points, the default.</summary>
    private const float MediumText = 12;

    /// <summary>The large text size in points.</summary>
    private const float LargeText = 16;

    /// <summary>The extra large text size in points.</summary>
    private const float ExtraLargeText = 24;

    /// <summary>The step the size buttons change text by, in points.</summary>
    private const float SizeStep = 1;

    /// <summary>Black, the default text colour.</summary>
    private const uint Black = 0x000000;

    /// <summary>The blue offered for text.</summary>
    private const uint TextBlue = 0x1F5FBF;

    /// <summary>The red offered for text.</summary>
    private const uint TextRed = 0xB3261E;

    /// <summary>The green offered for text.</summary>
    private const uint TextGreen = 0x2E7D32;

    /// <summary>One and a half line spacing.</summary>
    private const float OneAndAHalf = 1.5F;

    /// <summary>Double line spacing.</summary>
    private const float DoubleSpacing = 2F;

    /// <summary>Tight character spacing, in points.</summary>
    private const float TightSpacing = -0.5F;

    /// <summary>Wider character spacing, in points.</summary>
    private const float WiderSpacing = 2F;

    /// <summary>Initializes a new instance of the <see cref="AnnotationsViewModel"/> class.</summary>
    /// <param name="owner">The owning tab.</param>
    public AnnotationsViewModel(DocumentTabViewModel owner)
    {
        Owner = owner;
        Subscriptions =
        [

            .. this.WatchFilters(),
            .. this.WatchTextFormat()
        ];

        Subscriptions.Add(TabTasks.Follow(owner, TabTask.Annotate, this.WhenChanged(static x => x.IsAnnotating)));
        Subscriptions.Add(this.LoadFontFamilies().SubscribeSafe(static _ => { }, ErrorTrace.Write));
    }

    /// <summary>Gets the stamps offered, in menu order.</summary>
    public static string[] Stamps { get; } = ["APPROVED", "REVIEWED", "DRAFT", "CONFIDENTIAL", "FINAL", "NOT APPROVED"];

    /// <summary>Gets the line widths offered, by name, in menu order.</summary>
    public static AnnotationValueOption[] LineWidths { get; } = [new("Thin", ThinLine), new("Medium", MediumLine), new("Thick", ThickLine)];

    /// <summary>Gets the text sizes offered, by name, in menu order.</summary>
    public static AnnotationValueOption[] FontSizes { get; } = [new("Small", SmallText), new("Medium", MediumText), new("Large", LargeText), new("Extra large", ExtraLargeText)];

    /// <summary>Gets the author filter choice that shows everyone's comments.</summary>
    public static string Everyone => EveryoneName;

    /// <summary>Gets the type filter choices; the index is <see cref="FilterType"/>.</summary>
    public static IReadOnlyList<string> TypeFilterOptions { get; } = UiText.CreateChoices(
        [
        "All types",
        "Highlights and text marks",
        "Notes",
        "Drawings and shapes",
        "Text and callouts",
        "Stamps and signatures"
    ]);

    /// <summary>Gets the colour filter choices; the index is <see cref="FilterColor"/>, and 0 shows every colour.</summary>
    public static IReadOnlyList<string> ColorFilterOptions { get; } = UiText.CreateChoices(CommentListMixins.CreateColorFilterOptions());

    /// <summary>Gets the sort order choices; the index is <see cref="SortOrder"/>.</summary>
    public static IReadOnlyList<string> SortOptions { get; } = UiText.CreateChoices(
        [
        "Page",
        "Newest first",
        "Author",
        "Type",
        "Colour"
    ]);

    /// <summary>Gets the choices for filtering a note's latest review status.</summary>
    public static IReadOnlyList<string> ReviewFilterOptions { get; } = UiText.CreateChoices(
        ["Any review status", "No review status", "Accepted", "Rejected", "Cancelled", "Completed"]);

    /// <summary>Gets the text sizes offered in the size box, in points.</summary>
    public static float[] TextSizes { get; } = [6, 8, 9, 10, 11, 12, 14, 16, 18, 20, 24, 28, 32, 36, 48, 72];

    /// <summary>Gets the text colours offered, by name.</summary>
    public static TextColorOption[] TextColors { get; } =
        [
            new(nameof(Black), Black),
            new("Dark blue", AnnotationColors.Ink),
            new("Blue", TextBlue),
            new("Red", TextRed),
            new("Green", TextGreen)
        ];

    /// <summary>Gets the line spacings offered, by name.</summary>
    public static LineSpacingOption[] LineSpacings { get; } =
        [new(nameof(Single), 1F), new("Normal", TextFormat.DefaultLineSpacing), new("One and a half", OneAndAHalf), new(nameof(Double), DoubleSpacing)];

    /// <summary>Gets the character spacings offered, by name, in points.</summary>
    public static LineSpacingOption[] CharacterSpacings { get; } = [new(
            "Tight",
            TightSpacing), new("Normal", 0F), new("Wide", 1F), new("Wider", WiderSpacing)];

    /// <summary>Gets the interaction asking the user for text.</summary>
    public Interaction<TextPrompt, string?> PromptInteraction { get; } = new();

    /// <summary>Gets the interaction asking the user for a picture file to stamp; it returns the path, or <see langword="null"/>.</summary>
    public Interaction<RxVoid, string?> ChoosePictureInteraction { get; } = new();

    /// <summary>Gets or sets a value indicating whether the annotation tool row is shown.</summary>
    [Reactive]
    public partial bool IsAnnotating { get; set; }

    /// <summary>Gets the latest change annotating made to a page; the tab redraws the page it names.</summary>
    [Reactive]
    public partial PageChange LastPageChange { get; private set; }

    /// <summary>Gets or sets the active tool.</summary>
    [Reactive(
        nameof(IsSelectTool),
        nameof(IsHighlightTool),
        nameof(IsUnderlineTool),
        nameof(IsStrikeOutTool),
        nameof(IsDrawTool),
        nameof(IsNoteTool),
        nameof(IsTextTool),
        nameof(IsCaretTool),
        nameof(IsFreehandHighlightTool),
        nameof(ShapeLabel),
        nameof(StampButtonLabel))]
    public partial AnnotationTool Tool { get; set; }

    /// <summary>Gets or sets a value indicating whether the select tool is active.</summary>
    public bool IsSelectTool
    {
        get => Tool == AnnotationTool.Select;
        set => SelectTool(value, AnnotationTool.Select);
    }

    /// <summary>Gets or sets a value indicating whether the highlight tool is active.</summary>
    public bool IsHighlightTool
    {
        get => Tool == AnnotationTool.Highlight;
        set => SelectTool(value, AnnotationTool.Highlight);
    }

    /// <summary>Gets or sets a value indicating whether the underline tool is active.</summary>
    public bool IsUnderlineTool
    {
        get => Tool == AnnotationTool.Underline;
        set => SelectTool(value, AnnotationTool.Underline);
    }

    /// <summary>Gets or sets a value indicating whether the strikeout tool is active.</summary>
    public bool IsStrikeOutTool
    {
        get => Tool == AnnotationTool.StrikeOut;
        set => SelectTool(value, AnnotationTool.StrikeOut);
    }

    /// <summary>Gets or sets a value indicating whether the draw tool is active.</summary>
    public bool IsDrawTool
    {
        get => Tool == AnnotationTool.Draw;
        set => SelectTool(value, AnnotationTool.Draw);
    }

    /// <summary>Gets or sets a value indicating whether the note tool is active.</summary>
    public bool IsNoteTool
    {
        get => Tool == AnnotationTool.Note;
        set => SelectTool(value, AnnotationTool.Note);
    }

    /// <summary>Gets or sets a value indicating whether the text tool is active.</summary>
    public bool IsTextTool
    {
        get => Tool == AnnotationTool.Text;
        set => SelectTool(value, AnnotationTool.Text);
    }

    /// <summary>Gets or sets a value indicating whether the caret tool is active.</summary>
    public bool IsCaretTool
    {
        get => Tool == AnnotationTool.Caret;
        set => SelectTool(value, AnnotationTool.Caret);
    }

    /// <summary>Gets or sets a value indicating whether the freehand highlighter tool is active.</summary>
    public bool IsFreehandHighlightTool
    {
        get => Tool == AnnotationTool.FreehandHighlight;
        set => SelectTool(value, AnnotationTool.FreehandHighlight);
    }

    /// <summary>Gets the shape button's label: the shape being drawn, or "Shape".</summary>
    public string ShapeLabel => (AnnotationToolKinds.GetShapeKind(Tool) ?? AnnotationToolKinds.GetPolygonKind(Tool)) is { } kind ? AnnotationNames.Get(kind) : UiText.Get("Shape");

    /// <summary>Gets or sets the word on the stamp placed by the stamp tool.</summary>
    [Reactive(nameof(StampButtonLabel))]
    public partial string StampLabel { get; set; } = "APPROVED";

    /// <summary>Gets the stamp button's label: the stamp being placed, or "Stamp".</summary>
    public string StampButtonLabel => Tool == AnnotationTool.Stamp ? UiText.Format("Stamp: {0}", StampLabel) : UiText.Get("Stamp");

    /// <summary>Gets or sets the colour for new annotations, as 0xRRGGBB; lines, shapes, drawings and text use its deeper tone.</summary>
    [Reactive(nameof(ColorName))]
    public partial uint Color { get; set; } = AnnotationColors.Sand;

    /// <summary>Gets the name of the colour, shown beside its swatch.</summary>
    public string ColorName => AnnotationNames.GetColor(Color);

    /// <summary>Gets or sets the line width of new drawings, lines and shapes, in points.</summary>
    [Reactive(nameof(LineWidthName))]
    public partial float LineWidth { get; set; } = MediumLine;

    /// <summary>Gets the line width's name, shown on its button.</summary>
    public string LineWidthName => UiText.Format("Line: {0}", NameOf(LineWidths, LineWidth));

    /// <summary>Gets or sets the text size of new text boxes and callouts, in points.</summary>
    [Reactive(nameof(FontSizeName), nameof(CurrentTextFormat))]
    public partial float FontSize { get; set; } = MediumText;

    /// <summary>Gets the text size's name, shown on its button.</summary>
    public string FontSizeName => UiText.Format("Text: {0}", NameOf(FontSizes, FontSize));

    /// <summary>Gets the annotation picked with the select tool, outlined on the page.</summary>
    [Reactive]
    public partial PageAnnotation? Selected { get; internal set; }

    /// <summary>Gets a value indicating whether the document can be annotated.</summary>
    public bool CanAnnotate => Editor is not null;

    /// <summary>Gets the comment bubble currently open on the page, or <see langword="null"/> when none is open.</summary>
    [Reactive(
        nameof(HasBubble),
        nameof(IsExistingBubble),
        nameof(CanReplyInBubble),
        nameof(ShowBubbleReplies))]
    public partial AnnotationBubbleSession? ActiveBubble { get; internal set; }

    /// <summary>Gets a value indicating whether a comment bubble is open on the page.</summary>
    public bool HasBubble => ActiveBubble is not null;

    /// <summary>Gets a value indicating whether the open bubble belongs to an existing annotation.</summary>
    public bool IsExistingBubble => ActiveBubble is { IsExisting: true };

    /// <summary>Gets a value indicating whether the Reply button is shown in the open bubble.</summary>
    public bool CanReplyInBubble => ActiveBubble is { IsExisting: true } && !IsReplyingInBubble;

    /// <summary>Gets a value indicating whether existing replies are shown in the open bubble.</summary>
    public bool ShowBubbleReplies => ActiveBubble is { HasReplies: true };

    /// <summary>Gets or sets the note text being edited in the open bubble.</summary>
    [Reactive]
    public partial string BubbleNoteText { get; set; } = string.Empty;

    /// <summary>Gets or sets the reply text being typed in the open bubble.</summary>
    [Reactive]
    public partial string BubbleReplyText { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether the reply box is open inside the bubble.</summary>
    [Reactive(nameof(CanReplyInBubble))]
    public partial bool IsReplyingInBubble { get; set; }

    /// <summary>Gets a value indicating whether there is a change to undo.</summary>
    [Reactive]
    public partial bool CanUndo { get; internal set; }

    /// <summary>Gets a value indicating whether there is a change to redo.</summary>
    [Reactive]
    public partial bool CanRedo { get; internal set; }

    /// <summary>Gets or sets the review status filter, where zero shows every status.</summary>
    [Reactive]
    public partial int FilterReview { get; set; }

    /// <summary>Gets every annotation of the document, in page order.</summary>
    public ObservableCollection<AnnotationItemViewModel> Items { get; } = [];

    /// <summary>Gets the question that shows the window that filters and sorts the comment list, which the window answers when it is closed.</summary>
    public Interaction<AnnotationsViewModel, RxVoid> ShowFilterInteraction { get; } = new();

    /// <summary>Gets the annotations the list shows: <see cref="Items"/> filtered and sorted.</summary>
    public ObservableCollection<AnnotationItemViewModel> VisibleItems { get; } = [];

    /// <summary>Gets the author filter choices: everyone, then each author in the document.</summary>
    public ObservableCollection<string> AuthorOptions { get; } = [EveryoneName];

    /// <summary>Gets or sets the text the list is filtered by: words in the note, replies, author or type.</summary>
    [Reactive]
    public partial string FilterText { get; set; } = string.Empty;

    /// <summary>Gets or sets the type filter, an index into <see cref="TypeFilterOptions"/>.</summary>
    [Reactive]
    public partial int FilterType { get; set; }

    /// <summary>Gets or sets the colour filter, an index into <see cref="ColorFilterOptions"/>.</summary>
    [Reactive]
    public partial int FilterColor { get; set; }

    /// <summary>Gets or sets the author filter, one of <see cref="AuthorOptions"/>.</summary>
    [Reactive]
    public partial string FilterAuthor { get; set; } = EveryoneName;

    /// <summary>Gets or sets the sort order, an index into <see cref="SortOptions"/>.</summary>
    [Reactive]
    public partial int SortOrder { get; set; }

    /// <summary>Gets or sets a value indicating whether the list's filters and sort order are shown.</summary>
    [Reactive]
    public partial bool ShowFilters { get; set; }

    /// <summary>Gets a value indicating whether there are annotations but the filters hide all of them.</summary>
    [Reactive]
    public partial bool NoMatches { get; internal set; }

    /// <summary>Gets a number that changes when places to write are found, so the pages can be drawn again.</summary>
    [Reactive]
    public partial int RegionsVersion { get; internal set; }

    /// <summary>Gets the interaction that shows the selected note's review history.</summary>
    public Interaction<AnnotationItemViewModel, RxVoid> ShowReviewHistoryInteraction { get; } = new();

    /// <summary>Gets the format choice, which answers with the request's result: true for PDF, false for text, or null on cancellation.</summary>
    public Interaction<CommentSummaryFormatViewModel, bool?> CommentSummaryFormatInteraction { get; } = new();

    /// <summary>Gets the interaction showing the text properties dialog; the output says whether to apply it.</summary>
    public Interaction<TextPropertiesViewModel, bool> TextPropertiesInteraction { get; } = new();

    /// <summary>Gets or sets the font family of new and picked text.</summary>
    [Reactive(nameof(CurrentTextFormat))]
    public partial string FontFamily { get; set; } = StandardFontFamilies.Sans;

    /// <summary>Gets or sets a value indicating whether text is bold.</summary>
    [Reactive(nameof(CurrentTextFormat))]
    public partial bool IsBold { get; set; }

    /// <summary>Gets or sets a value indicating whether text is italic.</summary>
    [Reactive(nameof(CurrentTextFormat))]
    public partial bool IsItalic { get; set; }

    /// <summary>Gets or sets a value indicating whether text is underlined.</summary>
    [Reactive(nameof(CurrentTextFormat))]
    public partial bool IsUnderline { get; set; }

    /// <summary>Gets or sets how lines of text sit across their box.</summary>
    [Reactive(nameof(IsAlignedLeft), nameof(IsAlignedCenter), nameof(IsAlignedRight), nameof(CurrentTextFormat))]
    public partial TextBoxAlignment TextAlignment { get; set; }

    /// <summary>Gets or sets the line height as a multiple of the text size.</summary>
    [Reactive(nameof(SpacingName), nameof(CurrentTextFormat))]
    public partial float LineSpacing { get; set; } = TextFormat.DefaultLineSpacing;

    /// <summary>Gets or sets the extra space after each character, in points.</summary>
    [Reactive(nameof(SpacingName), nameof(CurrentTextFormat))]
    public partial float CharacterSpacing { get; set; }

    /// <summary>Gets or sets the number of comb boxes, one character each, or 0 for running text.</summary>
    [Reactive(nameof(CurrentTextFormat))]
    public partial int CombCells { get; set; }

    /// <summary>Gets or sets the text colour as 0xRRGGBB.</summary>
    [Reactive(nameof(TextColorName), nameof(CurrentTextFormat))]
    public partial uint TextColor { get; set; } = Black;

    /// <summary>Gets the families text can be written in: the built in three, then installed fonts once they are read.</summary>
    [Reactive]
    public partial string[] FontFamilies { get; internal set; } = StandardFontFamilies.All;

    /// <summary>Gets the text being typed on the page, or <see langword="null"/>.</summary>
    [Reactive(nameof(IsEditingText))]
    public partial TextEditSession? TextEdit { get; internal set; }

    /// <summary>Gets or sets the text in the on-page editor.</summary>
    [Reactive]
    public partial string EditingText { get; set; } = string.Empty;

    /// <summary>Gets a value indicating whether text is being typed on the page.</summary>
    public bool IsEditingText => TextEdit is not null;

    /// <summary>Gets or sets a value indicating whether lines start at the left.</summary>
    public bool IsAlignedLeft
    {
        get => TextAlignment == TextBoxAlignment.Left;
        set => this.Align(value, TextBoxAlignment.Left);
    }

    /// <summary>Gets or sets a value indicating whether lines are centred.</summary>
    public bool IsAlignedCenter
    {
        get => TextAlignment == TextBoxAlignment.Center;
        set => this.Align(value, TextBoxAlignment.Center);
    }

    /// <summary>Gets or sets a value indicating whether lines end at the right.</summary>
    public bool IsAlignedRight
    {
        get => TextAlignment == TextBoxAlignment.Right;
        set => this.Align(value, TextBoxAlignment.Right);
    }

    /// <summary>Gets the text colour's name.</summary>
    public string TextColorName => NameOf(TextColors, TextColor);

    /// <summary>Gets the spacing button's label: the line and character spacing by name.</summary>
    public string SpacingName => UiText.Format("Spacing: {0}, {1}", NameOf(LineSpacings, LineSpacing), NameOf(CharacterSpacings, CharacterSpacing));

    /// <summary>Gets the format text is typed in now.</summary>
    public TextFormat CurrentTextFormat => new TextFormat(
        FontFamily,
        FontSize,
        TextColor)
    {
        IsBold = IsBold,
        IsItalic = IsItalic,
        IsUnderline = IsUnderline,
        Alignment = TextAlignment,
        LineSpacing = LineSpacing,
        CharacterSpacing = CharacterSpacing,
        CombCells = CombCells,
    }.Clamped();

    /// <summary>Gets the author filter choice that shows everyone's comments.</summary>
    internal static string EveryoneName => UiText.Get("Everyone");

    /// <summary>Gets the owning tab.</summary>
    internal DocumentTabViewModel Owner { get; }

    /// <summary>Gets annotations read for hit testing, reused.</summary>
    internal List<PageAnnotation> Scratch { get; } = [];

    /// <summary>Gets replies read for one annotation, reused.</summary>
    internal List<AnnotationReply> ReplyScratch { get; } = [];

    /// <summary>Gets subscriptions keeping the filtered list up to date.</summary>
    internal MultipleDisposable Subscriptions { get; }

    /// <summary>Gets or sets the editor the list was last built from.</summary>
    internal IAnnotationEditor? ListedEditor { get; set; }

    /// <summary>Gets or sets a value indicating whether the list needs rebuilding the next time the panel is shown.</summary>
    internal bool ListStale { get; set; } = true;

    /// <summary>Gets or sets the picture placed by the stamp tool, or <see langword="null"/> to place the stamp's words.</summary>
    internal DecodedImage? Picture { get; set; }

    /// <summary>Gets the document's editor, or <see langword="null"/> when the document cannot be edited.</summary>
    internal IAnnotationEditor? Editor => DocumentFeature<IAnnotationEditor>.Get(Owner.TryGetDocument());

    /// <summary>Gets the changes that can be undone and redone.</summary>
    internal AnnotationHistory History { get; } = new();

    /// <summary>Gets or sets the editor the history belongs to.</summary>
    internal IAnnotationEditor? HistoryEditor { get; set; }

    /// <summary>Gets or sets the changes of the action being made, recorded together, or <see langword="null"/>.</summary>
    internal PendingChanges? Group { get; set; }

    /// <summary>Gets the reader of the places to write on pages.</summary>
    internal PdfFlatFormFinder Finder { get; } = new();

    /// <summary>Gets the places found on each page.</summary>
    internal Dictionary<int, PdfFormRegion[]> Regions { get; } = [];

    /// <summary>Gets the pages being read.</summary>
    internal HashSet<int> ReadingRegions { get; } = [];

    /// <summary>Gets or sets the document the places were found in.</summary>
    internal IDocument? RegionsDocument { get; set; }

    /// <summary>Gets or sets a value indicating whether the format is being loaded from text, so the change is not applied back to it.</summary>
    internal bool LoadingFormat { get; set; }

    /// <summary>Gets the text box editor, or <see langword="null"/> when the document cannot hold text boxes.</summary>
    internal ITextBoxEditor? TextBoxes => DocumentFeature<ITextBoxEditor>.Get(Owner.TryGetDocument());

    /// <summary>Gets the label of the stamp button while a picture stamp is chosen.</summary>
    private static string PictureStampLabel => UiText.Get("Picture");

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => Subscriptions.Dispose();

    /// <summary>Marks a place where text should be inserted, in the deeper tone of the chosen colour.</summary>
    /// <param name="page">The page.</param>
    /// <param name="location">The place: the caret hangs below this point with its tip on it.</param>
    /// <returns><see langword="true"/> when added.</returns>
    public bool AddCaret(int page, PagePoint location) =>
        this.EditorForChange() is { } editor && this.Added(page, editor.AddCaret(page, location, AnnotationColors.Deep(Color)));

    /// <summary>Asks for text and writes it as a callout where the page was dragged; the question ends with the view model.</summary>
    /// <param name="page">The page.</param>
    /// <param name="target">What the callout points at.</param>
    /// <param name="location">The top-left corner of the text.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void PlaceCallout(int page, PagePoint target, PagePoint location) =>
        Subscriptions.Add(this.AddCallout(page, target, location).SubscribeSafe(static _ => { }, ErrorTrace.Write));

    /// <summary>Picks an annotation, or clears the pick.</summary>
    /// <param name="annotation">The annotation.</param>
    public void Select(PageAnnotation? annotation) => Selected = annotation;

    /// <summary>Puts the open note away and clears the pick, as Escape does.</summary>
    public void Deselect()
    {
        CloseBubble();
        Selected = null;
    }

    /// <summary>Closes the open comment bubble without saving unkept edits.</summary>
    [ReactiveCommand]
    public void CloseBubble()
    {
        if (ActiveBubble is null)
        {
            return;
        }

        ActiveBubble = null;
        IsReplyingInBubble = false;
        BubbleNoteText = string.Empty;
        BubbleReplyText = string.Empty;
    }

    /// <summary>Saves the note text (and any typed reply) in the open bubble.</summary>
    /// <returns><see langword="true"/> when saved.</returns>
    [ReactiveCommand]
    public bool SaveBubble()
    {
        if (ActiveBubble is not { } bubble)
        {
            return false;
        }

        if (IsReplyingInBubble && !string.IsNullOrWhiteSpace(BubbleReplyText))
        {
            return SendBubbleReply();
        }

        if (bubble.NewNoteLocation is { } location)
        {
            return this.SaveNewNoteBubble(bubble.PageIndex, location);
        }

        if (bubble.Annotation is { } annotation)
        {
            this.SaveExistingBubbleNote(annotation);
            CloseBubble();
            return true;
        }

        return false;
    }

    /// <summary>Shows the reply box inside the open bubble.</summary>
    [ReactiveCommand]
    public void StartBubbleReply()
    {
        if (ActiveBubble is { IsExisting: true })
        {
            IsReplyingInBubble = true;
        }
    }

    /// <summary>Adds the typed reply to the open bubble's annotation and refreshes the bubble.</summary>
    /// <returns><see langword="true"/> when the reply was added.</returns>
    [ReactiveCommand]
    public bool SendBubbleReply()
    {
        if (ActiveBubble is not { Annotation: { } annotation } || string.IsNullOrWhiteSpace(BubbleReplyText) || this.EditorForChange() is not { } editor)
        {
            return false;
        }

        this.SaveExistingBubbleNote(annotation);
        var replyText = BubbleReplyText.Trim();
        if (!this.Added(annotation.PageIndex, editor.AddReply(annotation.PageIndex, annotation.Index, replyText, ReviewState.None)))
        {
            return false;
        }

        if (this.Find(annotation.PageIndex, annotation.Index) is { } updated)
        {
            _ = this.OpenBubble(updated, false);
        }
        else
        {
            CloseBubble();
        }

        return true;
    }

    /// <summary>Deletes the annotation shown in the open bubble and closes the bubble.</summary>
    [ReactiveCommand]
    public void DeleteBubbleAnnotation()
    {
        if (ActiveBubble is not { Annotation: { } annotation })
        {
            return;
        }

        CloseBubble();
        Delete(annotation);
    }

    /// <summary>Deletes an annotation; Undo puts it back.</summary>
    /// <param name="annotation">The annotation.</param>
    public void Delete(PageAnnotation? annotation)
    {
        if (annotation is null || this.EditorForChange()?.SetRemoved(annotation.PageIndex, annotation.Index, true) != true)
        {
            return;
        }

        if (Selected is { } selected && selected.PageIndex == annotation.PageIndex && selected.Index == annotation.Index)
        {
            Selected = null;
        }

        if (ActiveBubble is { Annotation: { } bubble } && bubble.PageIndex == annotation.PageIndex && bubble.Index == annotation.Index)
        {
            CloseBubble();
        }

        this.Record(new AnnotationDeleted(annotation.PageIndex, annotation.Index));
    }

    /// <summary>Asks for new note text for an annotation.</summary>
    /// <param name="annotation">The annotation.</param>
    /// <returns>A cold signal that ends once the note is changed or the question was given up.</returns>
    public IObservable<RxVoid> EditNote(PageAnnotation? annotation) =>
        annotation is null
            ? Signal.Return(RxVoid.Default)
            : PromptInteraction.Handle(new(
                LocalizedMessage.Get(UiText, "Edit Note"),
                LocalizedMessage.Get(UiText, "Note"),
                annotation.Contents,
                LocalizedMessage.Get(UiText, "Save Note"),
                true)).ToSignal()
                .Select(text => this.NoteEdited(annotation, text));

    /// <summary>Asks for a reply to a comment and adds it.</summary>
    /// <param name="annotation">The comment.</param>
    /// <returns>A cold signal that ends once the reply is added or the question was given up.</returns>
    public IObservable<RxVoid> Reply(PageAnnotation? annotation) =>
        annotation is null
            ? Signal.Return(RxVoid.Default)
            : PromptInteraction.Handle(new(
                LocalizedMessage.Get(UiText, ReplyKey),
                LocalizedMessage.Get(UiText, ReplyKey),
                string.Empty,
                LocalizedMessage.Get(UiText, ReplyKey),
                true)).ToSignal()
                .Select(text => this.Replied(annotation, text));

    /// <summary>Puts the tools away, keeping typed text, when they are out.</summary>
    internal void EndAnnotating()
    {
        if (!IsAnnotating)
        {
            return;
        }

        Done();
    }

    /// <summary>Asks a question and, when words are typed, makes the change they ask for.</summary>
    /// <param name="prompt">The question.</param>
    /// <param name="add">Makes the change from the words typed.</param>
    /// <returns>A cold signal that ends once the change is made or the question was given up.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal IObservable<RxVoid> Ask(TextPrompt prompt, Action<string> add) =>
        PromptInteraction.Handle(prompt).ToSignal()
            .Select(text => Typed(text, add));

    /// <summary>Redraws an edited page and refreshes its entries in the list.</summary>
    /// <param name="page">The page.</param>
    internal void Edited(int page)
    {
        LastPageChange = LastPageChange.Next(page);
        this.RefreshPage(page);
    }

    /// <summary>Finds the name of a value in a list of named choices.</summary>
    /// <param name="choices">The choices.</param>
    /// <param name="value">The value.</param>
    /// <returns>The name, or the value in points when it is not one of the choices.</returns>
    private static string NameOf(ReadOnlySpan<AnnotationValueOption> choices, float value)
    {
        foreach (var (name, choice) in choices)
        {
            if (Math.Abs(choice - value) < float.Epsilon)
            {
                return name;
            }
        }

        return UiText.Format("{0:0.#} pt", value);
    }

    /// <summary>Finds the name of a colour among named choices.</summary>
    /// <param name="choices">The choices.</param>
    /// <param name="color">The colour.</param>
    /// <returns>The name, or the colour in hexadecimal.</returns>
    private static string NameOf(ReadOnlySpan<TextColorOption> choices, uint color)
    {
        foreach (var (name, choice) in choices)
        {
            if (choice == color)
            {
                return name;
            }
        }

        return string.Create(CultureInfo.InvariantCulture, $"#{color:X6}");
    }

    /// <summary>Finds the name of a line-spacing value among its choices.</summary>
    /// <param name="choices">The available choices.</param>
    /// <param name="value">The spacing value.</param>
    /// <returns>The matching name, or the value in points.</returns>
    private static string NameOf(ReadOnlySpan<LineSpacingOption> choices, float value)
    {
        foreach (var choice in choices)
        {
            if (System.Math.Abs(choice.Value - value) < float.Epsilon)
            {
                return choice.Name;
            }
        }

        return UiText.Format("{0:0.#} pt", value);
    }

    /// <summary>Makes the change the words ask for, when any were typed.</summary>
    /// <param name="text">The words typed, or <see langword="null"/> when the question was given up.</param>
    /// <param name="add">Makes the change from the words typed.</param>
    /// <returns>The completion value.</returns>
    private static RxVoid Typed(string? text, Action<string> add)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            add(text);
        }

        return RxVoid.Default;
    }

    /// <inheritdoc/>
    void ILocalisationChildren.Refresh(HashSet<object> visited)
    {
        this.RaisePropertyChanged(nameof(ShapeLabel));
        this.RaisePropertyChanged(nameof(StampButtonLabel));
        this.RaisePropertyChanged(nameof(LineWidthName));
        this.RaisePropertyChanged(nameof(FontSizeName));
        this.RefreshAuthorCaption();
        this.RaisePropertyChanged(nameof(TextColorName));
        this.RaisePropertyChanged(nameof(SpacingName));
        LocalisationRefresh.RefreshCore(Items, visited);
        LocalisationRefresh.RefreshCore(Owner, visited);
    }

    /// <summary>Turns a tool on, or back to selecting when it is turned off.</summary>
    /// <param name="on">Whether the tool is being turned on.</param>
    /// <param name="tool">The tool.</param>
    private void SelectTool(bool on, AnnotationTool tool)
    {
        if (on)
        {
            Tool = tool;
        }
        else if (Tool == tool)
        {
            Tool = AnnotationTool.Select;
        }
    }

    /// <summary>Chooses a tool, or goes back to selecting when it is already the active one.</summary>
    /// <param name="tool">The tool.</param>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void SetTool(AnnotationTool tool) => Tool = Tool == tool ? AnnotationTool.Select : tool;

    /// <summary>Chooses a stamp's words and the stamp tool.</summary>
    /// <param name="label">The stamp's words; blank words keep the current stamp.</param>
    [ReactiveCommand]
    private void SetStamp(string? label)
    {
        if (!string.IsNullOrWhiteSpace(label))
        {
            StampLabel = label.Trim();
            Picture = null;
        }

        Tool = AnnotationTool.Stamp;
    }

    /// <summary>Asks for the person's own words for a stamp, then chooses the stamp tool.</summary>
    /// <returns>A signal that ends once the stamp tool is chosen or the question was given up.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> CustomStamp() =>
        Ask(
            new(
                LocalizedMessage.Get(UiText, "Custom Stamp"),
                LocalizedMessage.Get(UiText, "Words on the stamp"),
                string.Empty,
                LocalizedMessage.Get(UiText, "Use Stamp"),
                false),
            SetStamp);

    /// <summary>Asks for a picture, reads it on the pool, and chooses the stamp tool to place it.</summary>
    /// <returns>A signal that ends once the picture is read or the choice was given up.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> PictureStamp() =>
        ChoosePictureInteraction.Handle(RxVoid.Default).ToSignal()
            .Where(static path => path is { Length: > 0 })
            .SwitchMap(path => LoadPicture(Required.Value(path)));

    /// <summary>Reads a picture on the pool and chooses it for the stamp tool on the interface thread.</summary>
    /// <param name="path">The picture file.</param>
    /// <returns>A cold signal that ends once the picture is chosen or refused.</returns>
    private IObservable<RxVoid> LoadPicture(string path)
    {
        var head = Owner.Services.Head;
        return Signal.Start(() => head.LoadImage(path), TaskPoolSequencer.Default)
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Select(UsePicture);
    }

    /// <summary>Chooses a picture for the stamp tool.</summary>
    /// <param name="picture">The decoded picture, or <see langword="null"/> when it could not be read.</param>
    /// <returns>The completion value.</returns>
    private RxVoid UsePicture(DecodedImage? picture)
    {
        if (picture is null || picture.Width <= 0 || picture.Height <= 0)
        {
            Owner.SetNotice(LocalizedMessage.Get(UiText, "That picture could not be read. Choose a PNG, JPEG, BMP or WebP file."));
            return RxVoid.Default;
        }

        Picture = picture;
        StampLabel = PictureStampLabel;
        Tool = AnnotationTool.Stamp;
        return RxVoid.Default;
    }

    /// <summary>Shows the tools.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Start() => IsAnnotating = true;

    /// <summary>Hides the tools and goes back to selecting text.</summary>
    [ReactiveCommand]
    private void Done()
    {
        _ = this.CommitText();
        CloseBubble();
        Tool = AnnotationTool.Select;
        IsAnnotating = false;
    }

    /// <summary>Marks the selected text.</summary>
    /// <param name="request">What to mark, and the lines it covers.</param>
    /// <returns><see langword="true"/> when anything was marked.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool MarkSelection(MarkSelectionRequest request) => this.MarkText(request.Kind, request.Lines, request.Color);

    /// <summary>Asks for a note and adds it where the page was clicked.</summary>
    /// <param name="location">The page and point.</param>
    /// <returns>A signal that ends once the note is added or the question was given up.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> AddNoteHere(PageLocation location) => this.AddNote(location.Page, location.Point);

    /// <summary>Asks for text and writes it where the page was clicked.</summary>
    /// <param name="location">The page and point.</param>
    /// <returns>A signal that ends once the text is added or the question was given up.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> AddTextHere(PageLocation location) => this.AddText(location.Page, location.Point);

    /// <summary>Scrolls to an annotation and picks it.</summary>
    /// <param name="item">The sidebar item.</param>
    [ReactiveCommand]
    private void GoTo(AnnotationItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        Selected = item.Annotation;
        Owner.NavigateTo(item.Annotation.PageIndex, item.Annotation.Bounds, 0);
    }

    /// <summary>Opens the on-page bubble for an annotation; null opens for the selected one.</summary>
    /// <param name="item">The sidebar item, or <see langword="null"/>.</param>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void OpenBubbleFor(AnnotationItemViewModel? item) => _ = this.OpenBubble(item?.Annotation ?? Selected, false);

    /// <summary>Opens the on-page bubble with its reply box ready; null opens for the selected annotation.</summary>
    /// <param name="item">The sidebar item, or <see langword="null"/>.</param>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ReplyInBubbleFor(AnnotationItemViewModel? item) => _ = this.OpenBubble(item?.Annotation ?? Selected, true);

    /// <summary>Opens the on-page bubble to add a note where the page was clicked.</summary>
    /// <param name="location">The page and point.</param>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void BeginNoteBubbleHere(PageLocation location) => _ = this.BeginNoteBubble(location.Page, location.Point);

    /// <summary>Undoes the latest annotation change.</summary>
    [ReactiveCommand]
    private void Undo()
    {
        if (this.EditorForChange() is { } editor && History.Undo(editor) is { } change)
        {
            this.Replayed(change);
        }

        this.UpdateHistoryState();
    }

    /// <summary>Makes the latest undone annotation change again.</summary>
    [ReactiveCommand]
    private void Redo()
    {
        if (this.EditorForChange() is { } editor && History.Redo(editor) is { } change)
        {
            this.Replayed(change);
        }

        this.UpdateHistoryState();
    }

    /// <summary>Deletes an annotation; null deletes the selected one.</summary>
    /// <param name="item">The sidebar item.</param>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Delete(AnnotationItemViewModel? item) => Delete(item?.Annotation ?? Selected);

    /// <summary>Edits an annotation's note; null edits the selected one.</summary>
    /// <param name="item">The sidebar item.</param>
    /// <returns>A signal that ends once the note is changed or the question was given up.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> EditNote(AnnotationItemViewModel? item) => EditNote(item?.Annotation ?? Selected);

    /// <summary>Asks for a reply to an annotation; null replies to the selected one.</summary>
    /// <param name="item">The sidebar item.</param>
    /// <returns>A signal that ends once the reply is added or the question was given up.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> Reply(AnnotationItemViewModel? item) => Reply(item?.Annotation ?? Selected);

    /// <summary>Changes an annotation's colour.</summary>
    /// <param name="choice">The annotation and its new colour.</param>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void RecolorAnnotation(AnnotationColorChoice choice) => this.Recolor(choice.Annotation, choice.Color);

    /// <summary>Records a review status for a comment.</summary>
    /// <param name="choice">The comment and its status.</param>
    /// <returns><see langword="true"/> when recorded.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool SetAnnotationStatus(AnnotationStatusChoice choice) => this.SetStatus(choice.Annotation, choice.State);

    /// <summary>Chooses a colour by its name, such as "Yellow" or "Dark blue", and gives it to the picked annotation.</summary>
    /// <param name="name">The name, in English or in the interface language.</param>
    [ReactiveCommand]
    private void SetColor(string name)
    {
        foreach (var (colorName, color) in AnnotationColors.All)
        {
            // A menu passes the English name; a toolbar passes the name it shows.
            if (!string.Equals(colorName, name, StringComparison.Ordinal) && !string.Equals(UiText.Get(colorName), name, StringComparison.Ordinal))
            {
                continue;
            }

            Color = color;
            if (Selected is { } selected)
            {
                // Lines, shapes, drawings, text and stamps use the deeper tone, as they do when made.
                this.Recolor(selected, CommentEditMixins.UsesDeepTone(selected.Kind) ? AnnotationColors.Deep(color) : color);
            }

            return;
        }
    }

    /// <summary>Chooses a line width by its name, such as "Thick", and gives it to the picked annotation.</summary>
    /// <param name="name">The name.</param>
    [ReactiveCommand]
    private void SetLineWidth(string name)
    {
        foreach (var (widthName, width) in LineWidths)
        {
            if (!string.Equals(widthName, name, StringComparison.Ordinal))
            {
                continue;
            }

            LineWidth = width;
            _ = Selected is { } selected && this.Restyle(selected, width);
            return;
        }
    }

    /// <summary>Chooses a text size by its name, such as "Large", and gives it to the picked text box or callout.</summary>
    /// <param name="name">The name.</param>
    [ReactiveCommand]
    private void SetFontSize(string name)
    {
        foreach (var (sizeName, size) in FontSizes)
        {
            if (!string.Equals(sizeName, name, StringComparison.Ordinal))
            {
                continue;
            }

            FontSize = size;
            _ = Selected is { } selected && this.Resize(selected, size);
            return;
        }
    }

    /// <summary>
    /// Asks for a web address or a page and links the selected text to it. Each page the selection covers gets one link over the
    /// lines selected on it.
    /// </summary>
    /// <param name="lines">The selected lines, by page.</param>
    /// <returns>A signal that ends when the link is added or the question is given up.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> LinkSelection(IReadOnlyDictionary<int, List<PageRect>> lines)
    {
        if (!CanAnnotate || lines.Count == 0)
        {
            return Signal.Return(RxVoid.Default);
        }

        var asked = new TextPrompt(UiText.Get("Add a link"), UiText.Get("A web address such as https://example.com, or page: and a page number"), string.Empty, UiText.Get("Add the link"), false);
        return PromptInteraction.Handle(asked).ToSignal()
            .Select(target => target is { Length: > 0 } ? this.LinkLines(lines, target.Trim()) : RxVoid.Default);
    }

    /// <summary>Shows every annotation again.</summary>
    [ReactiveCommand]
    private void ClearFilter()
    {
        FilterText = string.Empty;
        FilterType = 0;
        FilterColor = 0;
        FilterReview = 0;
        FilterAuthor = AuthorOptions[0];
    }

    /// <summary>Shows the window that filters and sorts the comment list. The list changes as the choices do.</summary>
    /// <returns>A signal that ends when the window is closed.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> ShowFilter() => ShowFilterInteraction.Handle(this).ToSignal();

    /// <summary>Saves a PDF or text summary of the comments shown by the current filters.</summary>
    /// <returns>A signal that ends when saving finishes.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> SaveCommentSummary()
    {
        _ = this.ShowItems();
        if (VisibleItems.Count == 0)
        {
            Owner.SetNotice(LocalizedMessage.Get(UiText, "There are no visible comments to save."));
            return Signal.Return(RxVoid.Default);
        }

        AnnotationItemViewModel[] snapshot = [.. VisibleItems];
        return CommentSummaryFormatInteraction.Handle(new()).ToSignal()
            .SwitchMap(pdf => pdf switch
            {
                true => Owner.SaveLocalReport("-comment-summary.pdf", (stream, token) => LocalReviewReports.WriteCommentsPdfAsync(stream, snapshot, token)),
                false => Owner.SaveLocalReport("-comment-summary.txt", (stream, token) => LocalReviewReports.WriteCommentsAsync(stream, snapshot, token)),
                null => Signal.Return(RxVoid.Default),
            });
    }

    /// <summary>Shows review status changes and replies for the picked comment in recording order.</summary>
    /// <returns>A signal that ends when the history closes.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> ShowReviewHistory() =>
        Selected is { } note && Editor is { } editor
            ? ShowReviewHistoryInteraction.Handle(this.CreateItem(editor, note, Owner.GetPageDisplay(note.PageIndex))).ToSignal()
            : Signal.Return(RxVoid.Default);

    /// <summary>Makes text bigger by one point.</summary>
    [ReactiveCommand]
    private void GrowText() => FontSize = Math.Min(FontSize + SizeStep, TextFormat.MaxFontSize);

    /// <summary>Makes text smaller by one point.</summary>
    [ReactiveCommand]
    private void ShrinkText() => FontSize = Math.Max(FontSize - SizeStep, TextFormat.MinFontSize);

    /// <summary>Chooses a text colour by its name.</summary>
    /// <param name="name">The name, such as "Black".</param>
    [ReactiveCommand]
    private void SetTextColor(string name)
    {
        foreach (var (colorName, color) in TextColors)
        {
            if (!string.Equals(colorName, name, StringComparison.Ordinal))
            {
                continue;
            }

            TextColor = color;
            return;
        }
    }

    /// <summary>Chooses a line spacing by its name.</summary>
    /// <param name="name">The name, such as "Double".</param>
    [ReactiveCommand]
    private void SetLineSpacing(string name) => LineSpacing = CommentTextMixins.ValueOf(LineSpacings, name, LineSpacing);

    /// <summary>Chooses a character spacing by its name.</summary>
    /// <param name="name">The name, such as "Wide".</param>
    [ReactiveCommand]
    private void SetCharacterSpacing(string name) => CharacterSpacing = CommentTextMixins.ValueOf(CharacterSpacings, name, CharacterSpacing);

    /// <summary>Starts typing new text where the page was right-clicked.</summary>
    /// <param name="location">The page and point.</param>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void TypeTextHere(PageLocation location) => _ = this.BeginText(location.Page, location.Point, 0);

    /// <summary>Edits the picked text box in place.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void EditSelectedText() => _ = this.EditText(Selected);

    /// <summary>
    /// Shows every setting of the text being typed, or of the picked text box, in the text properties dialog, and
    /// applies them when accepted.
    /// </summary>
    /// <returns>A signal that ends once the settings are applied or the dialog was given up.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> EditTextProperties()
    {
        var edit = TextEdit;
        var target = edit is null ? Selected : null;
        var content = target is { Kind: AnnotationKind.TextBox } ? TextBoxes?.GetTextBox(target.PageIndex, target.Index) : null;
        var properties = this.PropertiesFor(edit, content);
        return properties is null
            ? Signal.Return(RxVoid.Default)
            : TextPropertiesInteraction.Handle(properties).ToSignal()
                .Where(static accepted => accepted)
                .Select(_ => this.PropertiesAccepted(edit, target, content, properties));
    }

    /// <summary>Keeps the typed text.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void FinishText() => _ = this.CommitText();

    /// <summary>Drops the text being typed without writing it.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void DropText() => this.CancelText();

    /// <summary>Turns bold on or off for the text being typed and the picked text box.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ToggleBold() => IsBold = !IsBold;

    /// <summary>Turns italic on or off for the text being typed and the picked text box.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ToggleItalic() => IsItalic = !IsItalic;

    /// <summary>Turns underlining on or off for the text being typed and the picked text box.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ToggleUnderline() => IsUnderline = !IsUnderline;

    /// <summary>Chooses how the lines of the text sit across its width.</summary>
    /// <param name="alignment">The alignment.</param>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void SetAlignment(TextBoxAlignment alignment) => TextAlignment = alignment;
}
