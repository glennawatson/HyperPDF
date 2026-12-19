// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>
/// The parts of a tab that are made on first use. Each has a property that reads it without making it and is raised when it is
/// made, so a layout can answer a part's questions from when the part exists without making it by binding.
/// </summary>
public sealed partial class DocumentTabViewModel
{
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
    public PagePresentationViewModel PagePresentation => _pagePresentation ??= Owned(new PagePresentationViewModel(this, _services));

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
    public SignaturesViewModel Signatures => _signatures ?? Loaded(Made(out _signatures, new(this, _services), nameof(SignaturesIfMade)), static made => made.Refresh());

    /// <summary>Gets the digital signature state once it has been used, or <see langword="null"/> before. Reading it does not make it.</summary>
    public SignaturesViewModel? SignaturesIfMade => _signatures;

    /// <summary>Gets the number of digital signatures in the open document.</summary>
    [Reactive]
    public partial int SignatureCount { get; private set; }

    /// <summary>Gets the tab's text recognition, created on first use.</summary>
    public TextRecognitionViewModel TextRecognition => TextRecognitionInUse ?? Announced(TextRecognitionInUse = Owned(new TextRecognitionViewModel(this, _services)));

    /// <summary>Gets focus Mode, created when first used.</summary>
    public FocusModeViewModel FocusMode => _focusMode ?? Made(out _focusMode, Owned(new FocusModeViewModel(this, _services)), nameof(FocusModeIfMade));

    /// <summary>Gets Focus Mode once it has been used, or <see langword="null"/> before. Reading it does not make it.</summary>
    public FocusModeViewModel? FocusModeIfMade => _focusMode;

    /// <summary>Gets the Read Aloud state, created when first used.</summary>
    public ReadAloudViewModel ReadAloud => _readAloud ?? Made(out _readAloud, Owned(new ReadAloudViewModel(this, _services)), nameof(ReadAloudIfMade));

    /// <summary>Gets Read Aloud once it has been used, or <see langword="null"/> before. Reading it does not make it.</summary>
    public ReadAloudViewModel? ReadAloudIfMade => _readAloud;

    /// <summary>Gets the form filling state.</summary>
    public FormsViewModel Forms => _forms ?? Made(out _forms, Owned(new FormsViewModel(this)), nameof(FormsIfMade));

    /// <summary>Gets the form filling state, or <see langword="null"/> until a form is first used.</summary>
    public FormsViewModel? FormsIfMade => _forms;

    /// <summary>Gets the Fill &amp; Sign state.</summary>
    public FillAndSignViewModel FillAndSign => _fillAndSign ?? Made(out _fillAndSign, new(this, _services), nameof(FillAndSignIfMade));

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
}
