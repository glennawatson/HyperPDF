// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Forms;
using HyperPdf.Core.Geometry;
using HyperPdf.Engine;
using HyperPdfLibrary.Forms.Detection;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.FormFilling;

/// <summary>Creates fillable text fields from detected lines and boxes.</summary>
public sealed partial class FormDesignViewModel
{
    /// <summary>Reads the drawn form areas.</summary>
    private readonly PdfFlatFormFinder _fieldFinder = new();

    /// <summary>Gets the review of possible fields for the current page.</summary>
    public Interaction<DetectedFormFieldsViewModel, bool> ReviewDetectedFieldsInteraction { get; } = new();

    /// <summary>Gets the field suggestions currently shown on the page.</summary>
    [Reactive]
    public partial DetectedFormFieldsViewModel? DetectedFieldsPreview { get; private set; }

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

    /// <summary>Identifies the document state read by detection.</summary>
    /// <param name="DocumentId">The loaded document's id.</param>
    /// <param name="ContentVersion">The page content version.</param>
    private readonly record struct DetectionSource(int DocumentId, int ContentVersion);
}
