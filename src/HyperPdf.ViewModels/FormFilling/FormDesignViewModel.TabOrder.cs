// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdf.Core.Forms;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.FormFilling;

/// <summary>Shows and edits the keyboard order of the page's fields.</summary>
public sealed partial class FormDesignViewModel
{
    /// <summary>Gets the dialog for editing the order of the current page's widgets.</summary>
    public Interaction<FormTabOrderViewModel, bool> ReviewTabOrderInteraction { get; } = new();

    /// <summary>Gets the order to draw over the page while it is being reviewed.</summary>
    [Reactive]
    public partial FormTabOrderViewModel? TabOrderPreview { get; private set; }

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
}
