// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using ReactiveUI.Binding;
using ReactiveUI.Primitives.Extensions;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>Shows the reading order on the page and connects the numbered regions to the Tags panel.</summary>
public sealed partial class TagsViewModel
{
    /// <summary>Gets whether the numbered overlay is on.</summary>
    [Reactive]
    public partial bool ShowReadingOrder { get; private set; }

    /// <summary>Gets the page and tagged regions to draw.</summary>
    [Reactive]
    public partial TagReadingOrderPage? ReadingOrderPage { get; private set; }

    /// <summary>Selects the editable tag under a pointer within the numbered overlay.</summary>
    /// <param name="page">The page clicked.</param>
    /// <param name="point">The point in page space.</param>
    /// <returns>Whether a region was selected.</returns>
    public bool SelectReadingRegion(int page, PagePoint point)
    {
        if (!ShowReadingOrder || ReadingOrderPage is not { } reading || page != reading.PageIndex)
        {
            return false;
        }

        foreach (var region in reading.Regions)
        {
            if (!region.Bounds.Contains(point) || FindItem(region.TagId) is not { } item)
            {
                continue;
            }

            SelectedItem = item;
            return true;
        }

        return false;
    }

    /// <summary>Shows or hides the numbered reading order overlay.</summary>
    [ReactiveCommand]
    private void ToggleReadingOrder()
    {
        ShowReadingOrder = !ShowReadingOrder;
        if (!ShowReadingOrder)
        {
            return;
        }

        _owner.IsTagsMode = true;
        _owner.SidebarVisible = true;
        _owner.SetNotice(LocalizedMessage.Get(UiText, "Select a numbered region. Use the Tags panel to change its order or type."));
    }

    /// <summary>Follows page navigation and tag edits while the overlay is active.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void FollowReadingOrder() => _subscriptions.Add(Signal.Merge(
            _owner.WhenChanged(static tab => tab.CurrentPageIndex).AsSignal(),
            this.WhenChanged(static tags => tags.EditVersion).AsSignal(),
            this.WhenChanged(static tags => tags.ShowReadingOrder).AsSignal())
        .SwitchMap(_ => ReadOrder())
        .SubscribeSafe(order => ReadingOrderPage = order, ErrorTrace.Write));

    /// <summary>Reads the current page's ordered regions on the pool.</summary>
    /// <returns>A signal giving the reading order, or null while it is hidden.</returns>
    private IObservable<TagReadingOrderPage?> ReadOrder()
    {
        if (!ShowReadingOrder || DocumentFeature<ITagEditor>.Get(_owner.TryGetDocument()) is not { } editor)
        {
            return Signal.Return<TagReadingOrderPage?>(null);
        }

        var page = _owner.CurrentPageIndex;
        return editor.ReadRegions(page)
            .SubscribeOn(TaskPoolSequencer.Default)
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Select(regions => ShowRegions(page, regions))
            .Catch<TagReadingOrderPage?, ObjectDisposedException>(static _ => Signal.Return<TagReadingOrderPage?>(null));
    }

    /// <summary>Prepares the labels or reports an untagged page.</summary>
    /// <param name="page">The page inspected.</param>
    /// <param name="regions">The tagged regions.</param>
    /// <returns>The numbered page.</returns>
    private TagReadingOrderPage? ShowRegions(int page, TagReadingRegion[] regions)
    {
        if (regions.Length == 0)
        {
            _owner.SetNotice(LocalizedMessage.Get(UiText, "There are no editable tagged regions on this page."));
            return null;
        }

        return new(page, regions);
    }
}
