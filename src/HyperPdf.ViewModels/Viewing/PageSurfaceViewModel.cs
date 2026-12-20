// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Geometry;
using HyperPdf.Core.Presentation;
using HyperPresentation.Controls.Sheets;
using HyperPresentation.Core.Input;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>What a tab's page view shows and does besides the pages: where it goes, how it turns and scrolls, its rulers and grid, and the pointer's shape.</summary>
[DebuggerDisplay("PageSurfaceViewModel: {Goal}, {Cursor}")]
public sealed partial class PageSurfaceViewModel : ReactiveObject, IDisposable
{
    /// <summary>How many pixels a second each step of the reading speed adds.</summary>
    private const double PixelsPerSecondPerStep = 20;

    /// <summary>The tab whose pages are shown.</summary>
    private readonly DocumentTabViewModel _tab;

    /// <summary>What the view follows for the life of the tab.</summary>
    private readonly MultipleDisposable _subscriptions;

    /// <summary>Initializes a new instance of the <see cref="PageSurfaceViewModel"/> class.</summary>
    /// <param name="tab">The tab.</param>
    internal PageSurfaceViewModel(DocumentTabViewModel tab)
    {
        _tab = tab;
        Keys = new PageKeyOverlay(tab);
        Reader = new PageReader(tab);
        _subscriptions =
        [
            tab.WhenChanged(static t => t.IsSelected).Where(static selected => selected).Take(1).SubscribeSafe(Start, ErrorTrace.Write),
            tab.WhenChanged(static t => t.Destination).Skip(1).SubscribeSafe(GoTo, ErrorTrace.Write),
            tab.PageTools.WhenChanged(static p => p.IsAutoScrolling, static p => p.AutoScrollSpeed, static (on, steps) => on ? steps * PixelsPerSecondPerStep : 0)
                .SubscribeSafe(speed => ScrollSpeed = speed, ErrorTrace.Write),
            tab.WhenChanged(static t => t.IsPresenting)
                .SwitchMap(presenting => presenting ? tab.PagePresentation.WhenChanged(static p => p.Current) : Signal.Return<PresentationStep?>(null))
                .SubscribeSafe(step => Turn = PageTurns.Of(step), ErrorTrace.Write),
            tab.PartChanges<PageGuidesViewModel>(static guides => guides.WhenChanged(
                    static g => g.ShowRulers,
                    static g => g.RulerUnit,
                    static g => g.ShowGrid,
                    static g => g.GridSpacing,
                    static (_, _, _, _) => RxVoid.Default))
                .SubscribeSafe(_ => ShowGuides(), ErrorTrace.Write),
            Signal.Merge(
                    tab.WhenChanged(static t => t.PageMarks, static t => t.ContentVersion, static (_, _) => RxVoid.Default).Skip(1),
                    tab.Reading.WhenChanged(static r => r.Version).Skip(1).Select(static _ => RxVoid.Default))
                .SubscribeSafe(_ => ReadingVersion++, ErrorTrace.Write),
        ];
    }

    /// <summary>Gets what takes the keys pressed on the pages before the view scrolls with them.</summary>
    public ISheetOverlay Keys { get; }

    /// <summary>Gets what tells a screen reader what is on the pages.</summary>
    public ISheetReader Reader { get; }

    /// <summary>Gets a number that changes when the page shown may read differently: its text, the text cursor, the selection, a field or a comment.</summary>
    [Reactive]
    public partial long ReadingVersion { get; private set; }

    /// <summary>Gets the pointer's shape for what is under it.</summary>
    [Reactive]
    public partial PointerCursor Cursor { get; internal set; } = PointerCursor.Arrow;

    /// <summary>Gets the place on the pages the view goes to.</summary>
    [Reactive]
    public partial SheetGoal Goal { get; private set; }

    /// <summary>Gets how the view turns to another page while presenting.</summary>
    [Reactive]
    public partial SheetTurn Turn { get; private set; }

    /// <summary>Gets how fast the pages scroll by themselves, in pixels a second, or 0 while they do not.</summary>
    [Reactive]
    public partial double ScrollSpeed { get; private set; }

    /// <summary>Gets the rulers, or <see langword="null"/> while they are off.</summary>
    [Reactive]
    public partial SheetRuler? Ruler { get; private set; }

    /// <summary>Gets the space between the lines of the grid in page units, or 0 while it is off.</summary>
    [Reactive]
    public partial double GridSpacing { get; private set; }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _subscriptions.Dispose();

    /// <summary>Scrolls no more than it takes to show an area, and not at all while it shows, as moving a text cursor needs.</summary>
    /// <param name="page">The page.</param>
    /// <param name="area">The area, in page units.</param>
    internal void Follow(int page, in PageRect area) =>
        Goal = new(Goal.Version + 1, default) { Area = new(page, area.Left, area.Top, area.Width, area.Height), IsGentle = true };

    /// <summary>Goes to a place the reader asked for: an area of a page a third of the way down the view, or a place at its top.</summary>
    /// <param name="place">The place.</param>
    private void GoTo(NavigationRequest place)
    {
        var page = PageDestinations.PageFor(in place, _tab.PageCount);
        var area = place.Target is { } target ? new SheetArea(page, target.Left, target.Top, target.Width, target.Height) : default(SheetArea?);
        Goal = new(Goal.Version + 1, new(page, place.OffsetFraction)) { Area = area };
    }

    /// <summary>Starts where the reader was: at the place asked for before there was a view, or where the document was left.</summary>
    /// <param name="isSelected">Always <see langword="true"/>.</param>
    private void Start(bool isSelected)
    {
        if (_tab.Destination.Version > 0)
        {
            GoTo(_tab.Destination);
            return;
        }

        var position = _tab.Position;
        Goal = new(Goal.Version + 1, new(position.PageIndex, position.OffsetFraction));
    }

    /// <summary>Shows or hides the rulers and the grid.</summary>
    private void ShowGuides()
    {
        var guides = _tab.Guides;
        Ruler = guides.ShowRulers ? new(guides.LabelInterval, guides.RulerDivisions, guides.RulerLabels) : null;
        GridSpacing = guides.ShowGrid ? guides.GridSpacing : 0;
    }

    /// <summary>Shows what is under the pointer, and moves what follows it.</summary>
    /// <param name="point">The point, in page units from the page's top left corner, or on no page.</param>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Hover(SheetPoint point) => Cursor = PageHover.Over(_tab, point);

    /// <summary>Keeps the reader's place as the pages scroll.</summary>
    /// <param name="spot">The place at the top of the view.</param>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ReportSpot(SheetSpot spot) => _tab.ReportPosition(new(spot.Sheet, spot.Down), _tab.CurrentPageIndex);

    /// <summary>Takes the speed the view set itself, which is 0 once it has scrolled to the end.</summary>
    /// <param name="speed">The speed.</param>
    [ReactiveCommand]
    private void ReportScrollSpeed(double speed)
    {
        if (speed == 0)
        {
            _tab.PageTools.IsAutoScrolling = false;
        }
    }
}
