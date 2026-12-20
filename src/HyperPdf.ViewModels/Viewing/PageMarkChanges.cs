// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.ViewModels.Finding;
using HyperPdf.ViewModels.FormFilling;
using HyperPdf.ViewModels.Markup;
using HyperPdf.ViewModels.Reading;
using HyperPdf.ViewModels.Sidebar;
using ReactiveUI.Primitives.Extensions;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Signals when the marks over a tab's pages are out of date. A part is followed from when it is first used, and is not made to be followed.</summary>
internal static class PageMarkChanges
{
    /// <summary>Signals when a mark that stays while the pointer moves has changed: search matches, guides, comments, places to write and numbered tags.</summary>
    /// <param name="tab">The tab.</param>
    /// <returns>The signal.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservable<RxVoid> Settled(DocumentTabViewModel tab) => Signal.Merge(
        tab.WhenChanged(static t => t.CurrentPageIndex, static t => t.LayoutVersion, static (_, _) => RxVoid.Default).Skip(1),
        tab.PartChanges<SearchViewModel>(static search => search.WhenChanged(static s => s.HighlightVersion).AsSignal()),
        tab.PartChanges<PageGuidesViewModel>(static guides => guides.WhenChanged(static g => g.GuideVersion).AsSignal()),
        tab.PartChanges<TagsViewModel>(static tags => tags.WhenChanged(static t => t.ShowReadingOrder, static t => t.ReadingOrderPage, static (_, _) => RxVoid.Default)),
        tab.WhenChanged(static t => t.AnnotationsInUse).KeepNotNull().SwitchMap(static marks => marks.WhenChanged(
            static m => m.LastPageChange,
            static m => m.Tool,
            static m => m.TextEdit,
            static m => m.RegionsVersion,
            static (_, _, _, _) => RxVoid.Default)));

    /// <summary>Signals when a mark of the tool in hand has changed: what is read aloud, picked, measured, placed or focused, and the text cursor.</summary>
    /// <param name="tab">The tab.</param>
    /// <returns>The signal.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservable<RxVoid> Live(DocumentTabViewModel tab) => Signal.Merge(
        tab.WhenChanged(static t => t.IsCaretMode, static t => t.LayoutVersion, static (isOn, _) => isOn).Skip(1).Select(isOn => Cursor(tab, isOn)),
        tab.PartChanges<ReadAloudViewModel>(static aloud => aloud.WhenChanged(
            static a => a.SpokenBounds,
            static a => a.SpokenWordBounds,
            static a => a.DimRest,
            static (_, _, _) => RxVoid.Default)),
        tab.WhenChanged(static t => t.AnnotationsInUse).KeepNotNull().SwitchMap(static marks => marks.WhenChanged(static m => m.Selected).AsSignal()),
        tab.PartChanges<PageContentEditViewModel>(static edit => edit.WhenChanged(
            static e => e.MarksVersion,
            static e => e.Selected,
            static e => e.IsEditing,
            static (_, _, _) => RxVoid.Default)),
        tab.PartChanges<FillAndSignViewModel>(static filling => filling.WhenChanged(static f => f.Placement).AsSignal()),
        tab.PartChanges<FormsViewModel>(static forms => forms.WhenChanged(static f => f.Focused, static f => f.Editing, static (_, _) => RxVoid.Default)),
        tab.PartChanges<MeasureViewModel>(static measure => measure.WhenChanged(
            static m => m.IsOn,
            static m => m.Mode,
            static m => m.IsFinished,
            static m => m.Result,
            static (_, _, _, _) => RxVoid.Default)));

    /// <summary>Puts the text cursor on the page when caret mode is turned on.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="isOn">Whether it is on.</param>
    /// <returns>The completion value.</returns>
    private static RxVoid Cursor(DocumentTabViewModel tab, bool isOn)
    {
        if (isOn)
        {
            PageCaret.Start(tab);
        }

        return RxVoid.Default;
    }
}
