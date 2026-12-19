// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Forms;
using HyperPdf.Core.Geometry;
using HyperPdf.Engine;
using HyperPdf.ViewModels.Viewing;
using HyperPdfLibrary.Forms.Detection;
using ReactiveUI;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.FormFilling;

/// <summary>Prepares a form: adds fields to the page, removes them and changes what they ask of the person filling them in.</summary>
[DebuggerDisplay("FormDesignViewModel: {Status}")]
public sealed partial class FormDesignViewModel : ReactiveObject, IDisposable
{
    /// <summary>The width of a new text field or drop-down list, as a share of the page's width.</summary>
    private const float FieldWidthShare = 0.4F;

    /// <summary>The height of a new text field or drop-down list, in points.</summary>
    private const float FieldHeight = 24F;

    /// <summary>The side of a new check box, in points.</summary>
    private const float CheckBoxSide = 18F;

    /// <summary>The width of a new button, in points.</summary>
    private const float ButtonWidth = 120F;

    /// <summary>The height of a new button, in points.</summary>
    private const float ButtonHeight = 28F;

    /// <summary>The first choice of a new list, and the value of the first button of a new radio pair.</summary>
    private const string FirstChoice = "First";

    /// <summary>The second choice of a new list, and the value of the second button of a new radio pair.</summary>
    private const string SecondChoice = "Second";

    /// <summary>The third choice of a new list box.</summary>
    private const string ThirdChoice = "Third";

    /// <summary>The choices a new list box shows at once.</summary>
    private const float ListBoxRows = 3F;

    /// <summary>The height of a new box to sign, in points.</summary>
    private const float SignatureHeight = 48F;

    /// <summary>Half the space between the two buttons of a new radio pair, in points.</summary>
    private const float RadioGap = 6F;

    /// <summary>Half of a length.</summary>
    private const float Half = 0.5F;

    /// <summary>The words of a new text field's tooltip.</summary>
    private const string FieldPrefix = "Field";

    /// <summary>The tab holding the document.</summary>
    private readonly DocumentTabViewModel _owner;

    /// <summary>Cancelled when the tab closes.</summary>
    private readonly CancellationDisposable _lifetime = new();

    /// <summary>Reads the drawn form areas.</summary>
    private readonly PdfFlatFormFinder _fieldFinder = new();

    /// <summary>Initializes a new instance of the <see cref="FormDesignViewModel"/> class.</summary>
    /// <param name="owner">The tab holding the document.</param>
    public FormDesignViewModel(DocumentTabViewModel owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        _owner = owner;
    }

    /// <summary>Gets what the last change did, in plain words.</summary>
    [Reactive]
    public partial string Status { get; private set; } = string.Empty;

    /// <summary>Gets a value indicating whether the open document can have its form prepared.</summary>
    public bool IsAvailable => _owner.IsLoaded && Designer is not null;

    /// <summary>Gets the review of possible fields for the current page.</summary>
    public Interaction<DetectedFormFieldsViewModel, bool> ReviewDetectedFieldsInteraction { get; } = new();

    /// <summary>Gets the field suggestions currently shown on the page.</summary>
    [Reactive]
    public partial DetectedFormFieldsViewModel? DetectedFieldsPreview { get; private set; }

    /// <summary>Gets the dialog for editing the order of the current page's widgets.</summary>
    public Interaction<FormTabOrderViewModel, bool> ReviewTabOrderInteraction { get; } = new();

    /// <summary>Gets the order to draw over the page while it is being reviewed.</summary>
    [Reactive]
    public partial FormTabOrderViewModel? TabOrderPreview { get; private set; }

    /// <summary>Gets what is said when a change asks for a field and none is picked, in the language in use now.</summary>
    private static string PickFirst => UiText.Get("Click a field to pick it first.");

    /// <summary>Gets the form designer of the open document.</summary>
    private IFormDesigner? Designer => DocumentFeature<IFormDesigner>.Get(_owner.TryGetDocument());

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _lifetime.Dispose();

    /// <summary>Finds a field name that no field of the form has: Field1, Field2 and on.</summary>
    /// <param name="fields">The form's fields.</param>
    /// <returns>The name.</returns>
    private static string NextName(ReadOnlySpan<FormFieldInfo> fields)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in fields)
        {
            _ = taken.Add(field.Name);
        }

        var number = 1;
        var name = string.Concat(FieldPrefix, number.ToString(CultureInfo.InvariantCulture));
        while (taken.Contains(name))
        {
            number++;
            name = string.Concat(FieldPrefix, number.ToString(CultureInfo.InvariantCulture));
        }

        return name;
    }

    /// <summary>Builds definitions only for the fields the author selected.</summary>
    /// <param name="review">The approved areas.</param>
    /// <param name="existing">The fields that already have names.</param>
    /// <returns>The field definitions to add in one edit.</returns>
    private static FormFieldDesign[] BuildDetectedFields(DetectedFormFieldsViewModel review, FormFieldInfo[] existing)
    {
        var taken = new HashSet<string>(existing.Length + review.SelectedCount, StringComparer.Ordinal);
        foreach (var field in existing)
        {
            _ = taken.Add(field.Name);
        }

        var designs = new FormFieldDesign[review.SelectedCount];
        var number = 1;
        var index = 0;
        foreach (var row in review.ChosenRows)
        {
            if ((uint)row >= (uint)review.Regions.Count)
            {
                continue;
            }

            var region = review.Regions[row];
            var name = NextDetectedName(taken, ref number);
            designs[index] = new(FormFieldKind.Text, name, [new(review.PageIndex, PageRect.FromEdges(region.Bounds.Left, region.Bounds.Top, region.Bounds.Right, region.Bounds.Bottom))])
            {
                Flags = region.Kind == PdfFormRegionKind.Comb ? FormDesignFlags.Comb : FormDesignFlags.None,
                MaxLength = region.Cells,
                FontSize = 0,
            };
            index++;
        }

        return index == designs.Length ? designs : designs[..index];
    }

    /// <summary>Finds the next free field name.</summary>
    /// <param name="taken">The names used by old and new fields.</param>
    /// <param name="number">The next suffix to try.</param>
    /// <returns>The reserved name.</returns>
    private static string NextDetectedName(HashSet<string> taken, ref int number)
    {
        while (true)
        {
            var name = string.Create(CultureInfo.InvariantCulture, $"{FieldPrefix}{number}");
            number++;
            if (taken.Add(name))
            {
                return name;
            }
        }
    }

    /// <summary>Checks whether a suggested area overlaps an existing widget.</summary>
    /// <param name="fields">The existing fields.</param>
    /// <param name="page">The page being detected.</param>
    /// <param name="area">The suggested area.</param>
    /// <returns>Whether an existing widget occupies the area.</returns>
    private static bool OverlapsWidget(FormFieldInfo[] fields, int page, PageRect area)
    {
        foreach (var field in fields)
        {
            foreach (var widget in field.Widgets)
            {
                var box = widget.Bounds;
                if (widget.PageIndex == page && area.Left < box.Right && box.Left < area.Right && area.Top < box.Bottom && box.Top < area.Bottom)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Maps the stored navigation sequence to the fields and positions it contains.</summary>
    /// <param name="order">The form's ordering service.</param>
    /// <param name="fields">The form's fields.</param>
    /// <param name="page">The page being edited.</param>
    /// <returns>The visible tab stops, in order.</returns>
    private static List<FormTabStop> GetTabStops(IFormOrder order, FormFieldInfo[] fields, int page)
    {
        var sequence = new List<int>();
        order.GetTabOrder(page, sequence);
        var byIndex = new Dictionary<int, FormTabStop>(sequence.Count);
        foreach (var field in fields)
        {
            foreach (var widget in field.Widgets)
            {
                if (widget.PageIndex == page)
                {
                    byIndex[widget.Index] = new(widget.Index, field.Tooltip ?? field.Name, widget.Bounds);
                }
            }
        }

        var stops = new List<FormTabStop>(sequence.Count);
        foreach (var index in sequence)
        {
            if (byIndex.TryGetValue(index, out var stop))
            {
                stops.Add(stop);
            }
        }

        return stops;
    }

    /// <summary>Adds a text field in the middle of the page being read.</summary>
    /// <returns>A signal that ends once the field is added.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> AddTextField() => Add(FormFieldKind.Text, FieldWidthShare, FieldHeight, null);

    /// <summary>Adds a check box in the middle of the page being read.</summary>
    /// <returns>A signal that ends once the field is added.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> AddCheckBox() => Add(FormFieldKind.CheckBox, 0F, CheckBoxSide, null);

    /// <summary>Adds a drop-down list in the middle of the page being read.</summary>
    /// <returns>A signal that ends once the field is added.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> AddDropDown() => Add(FormFieldKind.ComboBox, FieldWidthShare, FieldHeight, [new(FirstChoice, FirstChoice), new(SecondChoice, SecondChoice)]);

    /// <summary>Adds a list box showing three choices at once in the middle of the page being read.</summary>
    /// <returns>A signal that ends once the field is added.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> AddListBox() =>
        Add(FormFieldKind.ListBox, FieldWidthShare, FieldHeight * ListBoxRows, [new(FirstChoice, FirstChoice), new(SecondChoice, SecondChoice), new(ThirdChoice, ThirdChoice)]);

    /// <summary>Adds a box to sign in the middle of the page being read.</summary>
    /// <returns>A signal that ends once the field is added.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> AddSignatureField() => Add(FormFieldKind.Signature, FieldWidthShare, SignatureHeight, null);

    /// <summary>Adds a pair of radio buttons side by side in the middle of the page being read. Only one of a pair can be on.</summary>
    /// <returns>A signal that ends once the field is added.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> AddRadioButtons()
    {
        var page = PageBeingRead();
        var size = _owner.Source.PageSizes[page];
        var top = (size.Height - CheckBoxSide) * Half;
        var left = (size.Width * Half) - CheckBoxSide - RadioGap;
        FormWidgetDesign[] widgets =
        [
            new(page, new(left, top, CheckBoxSide, CheckBoxSide)) { ExportValue = FirstChoice },
            new(page, new(left + CheckBoxSide + RadioGap + RadioGap, top, CheckBoxSide, CheckBoxSide)) { ExportValue = SecondChoice },
        ];
        return Place(new(FormFieldKind.RadioButton, string.Empty, widgets), page);
    }

    /// <summary>Adds a button in the middle of the page being read.</summary>
    /// <returns>A signal that ends once the field is added.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> AddButton() => Add(FormFieldKind.PushButton, 0F, ButtonHeight, null);

    /// <summary>Removes the field that has the keyboard focus on the page.</summary>
    /// <returns>A signal that ends once the field is removed.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> RemoveFocused() => Run(
        static (designer, field) => designer.RemoveField(field.Name),
        UiText.Get("Removed the field."),
        PickFirst);

    /// <summary>Makes the focused field one that must be filled in, or one that need not be.</summary>
    /// <returns>A signal that ends once the field is changed.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> ToggleRequired() => Run(
        static (designer, field) => designer.ChangeField(
            field.Name,
            field.IsRequired ? new() { RemoveFlags = FormDesignFlags.Required } : new() { AddFlags = FormDesignFlags.Required }),
        UiText.Get("Changed whether the field must be filled in."),
        PickFirst);

    /// <summary>Makes the focused field one that cannot be changed, or one that can.</summary>
    /// <returns>A signal that ends once the field is changed.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> ToggleReadOnly() => Run(
        static (designer, field) => designer.ChangeField(
            field.Name,
            field.IsReadOnly ? new() { RemoveFlags = FormDesignFlags.ReadOnly } : new() { AddFlags = FormDesignFlags.ReadOnly }),
        UiText.Get("Changed whether the field can be changed."),
        PickFirst);

    /// <summary>Adds a field of a kind in the middle of the page being read.</summary>
    /// <param name="kind">The kind.</param>
    /// <param name="widthShare">The field's width as a share of the page's width, or 0 to use the height as the width.</param>
    /// <param name="height">The field's height in points.</param>
    /// <param name="options">The choices of a drop-down list, or <see langword="null"/>.</param>
    /// <returns>A cold signal that ends once the field is added.</returns>
    private IObservable<RxVoid> Add(FormFieldKind kind, float widthShare, float height, FormChoiceOption[]? options)
    {
        var page = PageBeingRead();
        var size = _owner.Source.PageSizes[page];
        var width = widthShare > 0 ? size.Width * widthShare : height;
        if (kind == FormFieldKind.PushButton)
        {
            width = ButtonWidth;
        }

        var bounds = new PageRect((size.Width - width) * Half, (size.Height - height) * Half, width, height);
        return Place(new(kind, string.Empty, [new(page, bounds)]) { Options = options ?? [] }, page);
    }

    /// <summary>Gets the page being read, kept inside the document.</summary>
    /// <returns>The page's index.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int PageBeingRead() => Math.Clamp(_owner.CurrentPageIndex, 0, Math.Max(0, _owner.Source.PageSizes.Length - 1));

    /// <summary>Adds a field with a name no other field has.</summary>
    /// <param name="template">The field's design, which still needs its name.</param>
    /// <param name="page">The page the field is on.</param>
    /// <returns>A cold signal that ends once the field is added.</returns>
    private IObservable<RxVoid> Place(FormFieldDesign template, int page) =>
        Designer is not { } designer
            ? Signal.Return(RxVoid.Default)
            : designer.GetFields()
                .SwitchMap(fields => Create(designer, NextName(fields), template, page))
                .TakeUntil(_lifetime.Token)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Catch<RxVoid, OperationCanceledException>(Stopped);

    /// <summary>Creates a field with a name no other field has.</summary>
    /// <param name="designer">The designer.</param>
    /// <param name="name">The field's name.</param>
    /// <param name="template">The field's design, which still needs its name.</param>
    /// <param name="page">The page the field is on.</param>
    /// <returns>A cold signal that ends once the field is created.</returns>
    private IObservable<RxVoid> Create(IFormDesigner designer, string name, FormFieldDesign template, int page)
    {
        var design = template with { Name = name, Caption = template.Kind == FormFieldKind.PushButton ? name : null };
        return designer.CreateField(design)
            .Select(result => Finish(result, page, UiText.Format("Added the field {0}. Drag it to where it belongs.", name)));
    }

    /// <summary>Runs a change on the field that has the focus.</summary>
    /// <param name="edit">The change, given the designer and the field.</param>
    /// <param name="done">What to say when it worked.</param>
    /// <param name="nothing">What to say when no field has the focus.</param>
    /// <returns>A cold signal that ends once the change is made.</returns>
    private IObservable<RxVoid> Run(Func<IFormDesigner, FormField, IObservable<DocumentEditResult>> edit, string done, string nothing)
    {
        if (Designer is not { } designer)
        {
            return Signal.Return(RxVoid.Default);
        }

        if (_owner.Forms.Focused is not { } field)
        {
            Status = nothing;
            return Signal.Return(RxVoid.Default);
        }

        return edit(designer, field)
            .TakeUntil(_lifetime.Token)
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Select(result => Finish(result, field.PageIndex, done))
            .Catch<RxVoid, OperationCanceledException>(Stopped);
    }

    /// <summary>Gives up quietly when the tab closed, and fails otherwise.</summary>
    /// <param name="error">The cancellation.</param>
    /// <returns>A signal that ends at once, or fails with the same error.</returns>
    private IObservable<RxVoid> Stopped(OperationCanceledException error) =>
        _lifetime.Token.IsCancellationRequested ? Signal.Return(RxVoid.Default) : Signal.Throw<RxVoid>(error);

    /// <summary>Shows what a change did, and has the pages drawn again when it worked.</summary>
    /// <param name="result">The outcome.</param>
    /// <param name="page">The page that changed.</param>
    /// <param name="done">What to say when it worked.</param>
    /// <returns>The completion value.</returns>
    private RxVoid Finish(DocumentEditResult result, int page, string done)
    {
        if (result.Succeeded)
        {
            _owner.ReportPageChange(page);
            _owner.Pages.Refresh();
        }

        Status = result.Succeeded ? done : result.Problem ?? UiText.Get("The form could not be changed.");
        return RxVoid.Default;
    }

    /// <summary>Finds fields on the current page and shows them for review.</summary>
    /// <returns>A signal ending when the review or edit ends.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> DetectFields()
    {
        if (Designer is not { } designer || !_owner.IsLoaded)
        {
            return Signal.Return(RxVoid.Default);
        }

        var page = PageBeingRead();
        var source = new DetectionSource(_owner.Source.Id, _owner.ContentVersion);
        Status = UiText.Format("Looking for blank fields on page {0}…", page + 1);
        return designer.GetFields()
            .SwitchMap(fields => DetectFields(designer, fields, page, source))
            .TakeUntil(_lifetime.Token)
            .Catch<RxVoid, OperationCanceledException>(Stopped);
    }

    /// <summary>Runs detection on the pool after preparing the page.</summary>
    /// <param name="designer">The open form design.</param>
    /// <param name="fields">The existing fields.</param>
    /// <param name="page">The page to inspect.</param>
    /// <param name="source">The document and content version inspected.</param>
    /// <returns>A signal ending after the user reviews the results.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> DetectFields(IFormDesigner designer, FormFieldInfo[] fields, int page, DetectionSource source) =>
        designer.Document.PreparePage(page)
            .SwitchMap(_ => Signal.FromAsync(token => Task.FromResult(FindNewAreas(designer.Document, page, fields, token)), _owner.LifetimeToken).SubscribeOn(TaskPoolSequencer.Default))
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .SwitchMap(regions => ReviewFields(designer, fields, new(page, regions), source));

    /// <summary>Finds form areas that do not already have fields.</summary>
    /// <param name="document">The open document.</param>
    /// <param name="page">The page to inspect.</param>
    /// <param name="fields">The existing fields.</param>
    /// <param name="token">Stops the work.</param>
    /// <returns>The detected empty areas.</returns>
    private List<PdfFormRegion> FindNewAreas(IDocument document, int page, FormFieldInfo[] fields, CancellationToken token)
    {
        var regions = new List<PdfFormRegion>();
        if (document is HyperPdfDocument { Library: { } library })
        {
            _fieldFinder.Find(library, page, regions, token);
        }

        _ = regions.RemoveAll(region => OverlapsWidget(fields, page, PageRect.FromEdges(region.Bounds.Left, region.Bounds.Top, region.Bounds.Right, region.Bounds.Bottom)));
        return regions;
    }

    /// <summary>Offers suggested fields and applies the selection.</summary>
    /// <param name="designer">The open form design.</param>
    /// <param name="existing">The existing fields.</param>
    /// <param name="review">The areas for the author to choose from.</param>
    /// <param name="source">The document and content version inspected.</param>
    /// <returns>A signal ending after the review or edit.</returns>
    private IObservable<RxVoid> ReviewFields(IFormDesigner designer, FormFieldInfo[] existing, DetectedFormFieldsViewModel review, DetectionSource source)
    {
        if (review.Regions.Count == 0)
        {
            Status = UiText.Get("No blank fields were found on this page.");
            return Signal.Return(RxVoid.Default);
        }

        Status = UiText.Format("{0} possible fields found.", review.Regions.Count);
        DetectedFieldsPreview = review;
        return ReviewDetectedFieldsInteraction.Handle(review).ToSignal()
            .SwitchMap(accepted => accepted && review.SelectedCount > 0
                ? ApplyDetectedFields(designer, existing, review, source)
                : Signal.Return(RxVoid.Default))
            .Finally(() => DetectedFieldsPreview = null);
    }

    /// <summary>Applies the approved fields if the inspected page is current.</summary>
    /// <param name="designer">The open form design.</param>
    /// <param name="existing">The existing fields.</param>
    /// <param name="review">The selected areas.</param>
    /// <param name="source">The document and content version inspected.</param>
    /// <returns>A signal ending after the edit.</returns>
    private IObservable<RxVoid> ApplyDetectedFields(IFormDesigner designer, FormFieldInfo[] existing, DetectedFormFieldsViewModel review, DetectionSource source)
    {
        if (source.DocumentId != _owner.Source.Id || source.ContentVersion != _owner.ContentVersion)
        {
            Status = UiText.Get("The pages changed. Detect fields again before adding them.");
            return Signal.Return(RxVoid.Default);
        }

        var designs = BuildDetectedFields(review, existing);
        return designer.CreateFields(designs)
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Select(result => Finish(result, review.PageIndex, UiText.Format("Added {0} fillable fields.", designs.Length)));
    }

    /// <summary>Opens the tab order editor for the page being read.</summary>
    /// <returns>A signal ending when the editor or save ends.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> EditTabOrder()
    {
        if (Designer is not { } designer || DocumentFeature<IFormOrder>.Get(designer.Document) is not { } order)
        {
            return Signal.Return(RxVoid.Default);
        }

        var page = PageBeingRead();
        var sourceId = _owner.Source.Id;
        var content = _owner.ContentVersion;
        return designer.GetFields()
            .Select(fields => GetTabStops(order, fields, page))
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .SwitchMap(stops => ShowTabOrder(order, new(page, stops), sourceId, content))
            .TakeUntil(_lifetime.Token)
            .Catch<RxVoid, OperationCanceledException>(Stopped);
    }

    /// <summary>Offers the current order, then saves any chosen change.</summary>
    /// <param name="order">The form's ordering service.</param>
    /// <param name="preview">The editable tab order.</param>
    /// <param name="sourceId">The document id before editing.</param>
    /// <param name="content">The version of the page content.</param>
    /// <returns>A signal ending when the editor or save ends.</returns>
    private IObservable<RxVoid> ShowTabOrder(IFormOrder order, FormTabOrderViewModel preview, int sourceId, int content)
    {
        if (preview.Stops.Count < 2)
        {
            Status = UiText.Get("This page has fewer than two fillable fields.");
            return Signal.Return(RxVoid.Default);
        }

        TabOrderPreview = preview;
        return ReviewTabOrderInteraction.Handle(preview).ToSignal()
            .SwitchMap(accepted => accepted ? ApplyTabOrder(order, preview, sourceId, content) : Signal.Return(RxVoid.Default))
            .Finally(() => TabOrderPreview = null);
    }

    /// <summary>Checks the page has not changed and writes the chosen navigation order.</summary>
    /// <param name="order">The form's ordering service.</param>
    /// <param name="preview">The final order.</param>
    /// <param name="sourceId">The document id before editing.</param>
    /// <param name="content">The version of the page content.</param>
    /// <returns>A signal ending when the save ends.</returns>
    private IObservable<RxVoid> ApplyTabOrder(IFormOrder order, FormTabOrderViewModel preview, int sourceId, int content)
    {
        if (sourceId != _owner.Source.Id || content != _owner.ContentVersion)
        {
            Status = UiText.Get("The fields changed. Open the tab order editor again.");
            return Signal.Return(RxVoid.Default);
        }

        return preview.Version == 0
            ? Signal.Return(RxVoid.Default)
            : order.SetTabOrder(preview.PageIndex, preview.ToOrder())
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Select(result => Finish(result, preview.PageIndex, UiText.Get("Changed the form's tab order on this page.")));
    }

    /// <summary>Identifies the document state read by detection.</summary>
    /// <param name="DocumentId">The loaded document's id.</param>
    /// <param name="ContentVersion">The page content version.</param>
    private readonly record struct DetectionSource(int DocumentId, int ContentVersion);
}
