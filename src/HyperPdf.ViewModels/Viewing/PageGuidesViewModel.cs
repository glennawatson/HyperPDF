// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Geometry;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Controls optional rulers, guides and object snapping for an open PDF.</summary>
[DebuggerDisplay("PageGuidesViewModel: grid {ShowGrid}, rulers {ShowRulers}, snapping {SnapToGrid}")]
public sealed partial class PageGuidesViewModel : ReactiveObject
{
    /// <summary>The number of PDF points per inch.</summary>
    private const int PointsPerInch = 72;

    /// <summary>The number of millimetres per inch.</summary>
    private const float MillimetresPerInch = 25.4F;

    /// <summary>The distance between labels on a millimetre ruler.</summary>
    private const int MillimetresPerLabel = 25;

    /// <summary>How close an object edge must be to a guide, in screen pixels.</summary>
    private const double GuideSnapPixels = 6;

    /// <summary>Divides a 72-point interval into 12-point steps.</summary>
    private const int PointDivisions = 6;

    /// <summary>Divides 25 millimetres into 5-millimetre steps.</summary>
    private const int MillimetreDivisions = 5;

    /// <summary>Divides an inch into eighths.</summary>
    private const int InchDivisions = 8;

    /// <summary>Half of the page dimension.</summary>
    private const float Half = 0.5F;

    /// <summary>The initial grid square size in points.</summary>
    private const int DefaultSpacing = 36;

    /// <summary>The minimum supported grid interval.</summary>
    private const int MinimumSpacing = 4;

    /// <summary>The number of prepared labels for ruler ticks.</summary>
    private const int LabelCount = 256;

    /// <summary>The tab owning the overlays.</summary>
    private readonly DocumentTabViewModel _owner;

    /// <summary>Guides by zero-based page number.</summary>
    private readonly Dictionary<int, List<PageGuide>> _guides = [];

    /// <summary>Labels for the point distances, built outside drawing.</summary>
    private string[] _labels = [];

    /// <summary>The source version to which the guides refer.</summary>
    private int _sourceId;

    /// <summary>Initializes a new instance of the <see cref="PageGuidesViewModel"/> class.</summary>
    /// <param name="owner">The tab.</param>
    internal PageGuidesViewModel(DocumentTabViewModel owner) => _owner = owner;

    /// <summary>Gets the prompt used for a guide's position or grid size.</summary>
    public Interaction<TextPrompt, string?> PositionInteraction { get; } = new();

    /// <summary>Gets whether to draw page rulers.</summary>
    [Reactive]
    public partial bool ShowRulers { get; private set; }

    /// <summary>Gets whether to draw the grid.</summary>
    [Reactive]
    public partial bool ShowGrid { get; private set; }

    /// <summary>Gets whether to snap dragged objects.</summary>
    [Reactive]
    public partial bool SnapToGrid { get; private set; }

    /// <summary>Gets whether to snap dragged objects to nearby guides.</summary>
    [Reactive]
    public partial bool SnapToGuides { get; private set; }

    /// <summary>Gets the orientation of the next guide to place with the pointer.</summary>
    [Reactive]
    public partial bool? PlaceVerticalGuide { get; private set; }

    /// <summary>Gets the units displayed on the rulers.</summary>
    [Reactive]
    public partial PageRulerUnit RulerUnit { get; private set; }

    /// <summary>Gets the ruler distance between labelled ticks, in points.</summary>
    public float LabelInterval => RulerUnit == PageRulerUnit.Millimetres ? PointsPerInch * MillimetresPerLabel / MillimetresPerInch : PointsPerInch;

    /// <summary>Gets the number of equal steps between labelled ticks.</summary>
    public int RulerDivisions => RulerUnit switch
    {
        PageRulerUnit.Millimetres => MillimetreDivisions,
        PageRulerUnit.Inches => InchDivisions,
        _ => PointDivisions,
    };

    /// <summary>Gets the grid spacing in page points.</summary>
    [Reactive]
    public partial int GridSpacing { get; private set; } = DefaultSpacing;

    /// <summary>Gets a number that changes when a guide is added or removed.</summary>
    [Reactive]
    public partial int GuideVersion { get; private set; }

    /// <summary>Gets whether any guides apply to the current document.</summary>
    public bool HasGuides => _sourceId == _owner.Source.Id && _guides.Count > 0;

    /// <summary>Gets the guides on a page of the current document version.</summary>
    /// <param name="page">The page index.</param>
    /// <returns>The reference lines.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IReadOnlyList<PageGuide> GetPageGuides(int page) =>
        _sourceId == _owner.Source.Id && _guides.TryGetValue(page, out var guides) ? guides : [];

    /// <summary>Gets a prepared ruler label.</summary>
    /// <param name="ordinal">The label position.</param>
    /// <returns>The distance label, or empty at a very large distance.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public string Label(int ordinal) => (uint)ordinal < (uint)_labels.Length ? _labels[ordinal] : string.Empty;

    /// <summary>Snaps the dragged object's top-left corner to a grid intersection.</summary>
    /// <param name="origin">The object's original rectangle.</param>
    /// <param name="delta">The proposed drag distance.</param>
    /// <returns>The snapped drag distance.</returns>
    public PagePoint Snap(PageRect origin, PagePoint delta)
    {
        var interval = GridSpacing;
        return new(
            (MathF.Round((origin.Left + delta.X) / interval) * interval) - origin.Left,
            (MathF.Round((origin.Top + delta.Y) / interval) * interval) - origin.Top);
    }

    /// <summary>Snaps the dragged object to enabled alignment aids.</summary>
    /// <param name="page">The page being edited.</param>
    /// <param name="origin">The object's original rectangle.</param>
    /// <param name="delta">The proposed drag distance.</param>
    /// <param name="pixelsPerPoint">The current page's scale on screen.</param>
    /// <returns>The snapped drag distance.</returns>
    public PagePoint Snap(int page, PageRect origin, PagePoint delta, double pixelsPerPoint)
    {
        var grid = SnapToGrid ? Snap(origin, delta) : delta;
        if (!SnapToGuides)
        {
            return grid;
        }

        var lines = GetPageGuides(page);
        var tolerance = (float)(GuideSnapPixels / pixelsPerPoint);
        var left = origin.Left + delta.X;
        var top = origin.Top + delta.Y;
        return new(
            SnapAxis(lines, true, left, origin.Right + delta.X, tolerance, origin.Left + grid.X) - origin.Left,
            SnapAxis(lines, false, top, origin.Bottom + delta.Y, tolerance, origin.Top + grid.Y) - origin.Top);
    }

    /// <summary>Places a guide at the chosen point on the page.</summary>
    /// <param name="page">The page clicked.</param>
    /// <param name="point">The click in page space.</param>
    /// <returns>Whether a guide was placed.</returns>
    public bool PlaceGuide(int page, PagePoint point)
    {
        if (PlaceVerticalGuide is not { } vertical || (uint)page >= (uint)_owner.Source.PageSizes.Length)
        {
            return false;
        }

        AddGuide(page, _owner.Source.Id, vertical, vertical ? point.X : point.Y);
        PlaceVerticalGuide = null;
        _owner.SetNotice(LocalizedMessage.Get(UiText, "Placed the guide."));
        return true;
    }

    /// <summary>Cancels a guide placement that is waiting for a click.</summary>
    /// <returns>Whether there was a placement to cancel.</returns>
    public bool CancelGuidePlacement()
    {
        if (PlaceVerticalGuide is null)
        {
            return false;
        }

        PlaceVerticalGuide = null;
        _owner.SetNotice(LocalizedMessage.Get(UiText, "Guide placement cancelled."));
        return true;
    }

    /// <summary>Aligns the closest of the two edges on one axis.</summary>
    /// <param name="lines">The guides on the current page.</param>
    /// <param name="vertical">The guide orientation.</param>
    /// <param name="leading">The position of the left or top edge.</param>
    /// <param name="trailing">The position of the right or bottom edge.</param>
    /// <param name="tolerance">The maximum distance to a guide in points.</param>
    /// <param name="fallback">The leading edge's position when no guide is close.</param>
    /// <returns>The leading edge after snapping either edge.</returns>
    private static float SnapAxis(IReadOnlyList<PageGuide> lines, bool vertical, float leading, float trailing, float tolerance, float fallback)
    {
        var closest = tolerance;
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            if (line.Vertical != vertical)
            {
                continue;
            }

            var leadShift = line.Points - leading;
            var trailShift = line.Points - trailing;
            var leadDistance = MathF.Abs(leadShift);
            var trailDistance = MathF.Abs(trailShift);
            var distance = MathF.Min(leadDistance, trailDistance);
            if (distance > closest)
            {
                continue;
            }

            closest = distance;
            fallback = leading + (leadDistance <= trailDistance ? leadShift : trailShift);
        }

        return fallback;
    }

    /// <summary>Turns the rulers on or off.</summary>
    [ReactiveCommand]
    private void ToggleRulers()
    {
        if (_labels.Length == 0)
        {
            BuildLabels();
        }

        ShowRulers = !ShowRulers;
    }

    /// <summary>Turns the grid on or off.</summary>
    [ReactiveCommand]
    private void ToggleGrid() => ShowGrid = !ShowGrid;

    /// <summary>Turns grid snapping on or off.</summary>
    [ReactiveCommand]
    private void ToggleSnap() => SnapToGrid = !SnapToGrid;

    /// <summary>Turns guide snapping on or off.</summary>
    [ReactiveCommand]
    private void ToggleGuideSnap() => SnapToGuides = !SnapToGuides;

    /// <summary>Changes the ruler's units.</summary>
    /// <param name="unit">The units to show.</param>
    [ReactiveCommand]
    private void ChangeRulerUnit(PageRulerUnit unit)
    {
        RulerUnit = unit;
        BuildLabels();
        ShowRulers = true;
        GuideVersion++;
    }

    /// <summary>Starts placing a horizontal or vertical guide with a click.</summary>
    /// <param name="vertical">The guide orientation.</param>
    [ReactiveCommand]
    private void StartGuidePlacement(bool vertical)
    {
        PlaceVerticalGuide = vertical;
        _owner.SetNotice(LocalizedMessage.Get(UiText, "Click the page to place the guide. Press Escape to cancel."));
    }

    /// <summary>Prepares ruler labels in the selected units outside the draw loop.</summary>
    private void BuildLabels()
    {
        var labels = new string[LabelCount];
        for (var i = 0; i < labels.Length; i++)
        {
            labels[i] = RulerUnit switch
            {
                PageRulerUnit.Millimetres => UiText.Format("{0} mm", i * MillimetresPerLabel),
                PageRulerUnit.Inches => UiText.Format("{0} in", i),
                _ => UiText.Format("{0} pt", i * PointsPerInch),
            };
        }

        _labels = labels;
    }

    /// <summary>Asks where a horizontal guide belongs.</summary>
    /// <returns>A signal ending when the guide is placed or cancelled.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> AddHorizontalGuide() => AskGuide(false);

    /// <summary>Asks where a vertical guide belongs.</summary>
    /// <returns>A signal ending when the guide is placed or cancelled.</returns>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> AddVerticalGuide() => AskGuide(true);

    /// <summary>Removes the guides from the current page.</summary>
    [ReactiveCommand]
    private void ClearPageGuides()
    {
        if (_guides.Remove(_owner.CurrentPageIndex))
        {
            GuideVersion++;
        }
    }

    /// <summary>Asks how many points wide a grid square should be.</summary>
    /// <returns>A signal ending when the change is accepted or cancelled.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> SetGridSpacing()
    {
        var prompt = new TextPrompt(
            UiText.Get("Grid Spacing"),
            UiText.Get("Points between grid lines (at least 4)"),
            GridSpacing.ToString(CultureInfo.CurrentCulture),
            UiText.Get("Set Spacing"),
            false);
        return PositionInteraction.Handle(prompt).ToSignal().Select(ApplySpacing);
    }

    /// <summary>Asks for a guide position on the page being read.</summary>
    /// <param name="vertical">Whether to measure from the left edge.</param>
    /// <returns>A signal ending with the choice.</returns>
    private IObservable<RxVoid> AskGuide(bool vertical)
    {
        var page = _owner.CurrentPageIndex;
        if ((uint)page >= (uint)_owner.Source.PageSizes.Length)
        {
            return Signal.Return(RxVoid.Default);
        }

        var size = _owner.Source.PageSizes[page];
        var extent = vertical ? size.Width : size.Height;
        var id = _owner.Source.Id;
        var label = UiText.Get(vertical ? "Points from the left page edge" : "Points from the top page edge");
        var text = (extent * Half).ToString("0.##", CultureInfo.CurrentCulture);
        return PositionInteraction.Handle(new(UiText.Get("Add Page Guide"), label, text, UiText.Get("Add Guide"), false)).ToSignal()
            .Select(value => ApplyGuide(page, id, vertical, extent, value));
    }

    /// <summary>Applies a validated guide position to the page.</summary>
    /// <param name="page">The page the guide belongs to.</param>
    /// <param name="source">The version of the open PDF when the guide was requested.</param>
    /// <param name="vertical">Whether the guide is vertical.</param>
    /// <param name="extent">The page size along the chosen axis.</param>
    /// <param name="text">The entered position.</param>
    /// <returns>The completion value.</returns>
    private RxVoid ApplyGuide(int page, int source, bool vertical, float extent, string? text)
    {
        if (text is null || source != _owner.Source.Id)
        {
            return RxVoid.Default;
        }

        if (!float.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out var points) || !float.IsFinite(points) || points < 0F || points > extent)
        {
            _owner.SetNotice(LocalizedMessage.Format(UiText, "Enter a position from 0 to {0:0.##} points.", extent));
            return RxVoid.Default;
        }

        AddGuide(page, source, vertical, points);
        return RxVoid.Default;
    }

    /// <summary>Adds a guide to the current document version.</summary>
    /// <param name="page">The guide's page.</param>
    /// <param name="source">The document version.</param>
    /// <param name="vertical">The guide orientation.</param>
    /// <param name="points">The guide position in PDF points.</param>
    private void AddGuide(int page, int source, bool vertical, float points)
    {
        if (_sourceId != source)
        {
            _guides.Clear();
            _sourceId = source;
        }

        ref var guides = ref System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrAddDefault(_guides, page, out _);
        (guides ??= []).Add(new(vertical, points));
        GuideVersion++;
    }

    /// <summary>Applies a valid grid interval.</summary>
    /// <param name="text">The entered spacing.</param>
    /// <returns>The completion value.</returns>
    private RxVoid ApplySpacing(string? text)
    {
        if (text is null)
        {
            return RxVoid.Default;
        }

        if (int.TryParse(text, NumberStyles.Integer, CultureInfo.CurrentCulture, out var spacing) && spacing >= MinimumSpacing)
        {
            GridSpacing = spacing;
        }
        else
        {
            _owner.SetNotice(LocalizedMessage.Get(UiText, "Enter a whole number of points, 4 or more."));
        }

        return RxVoid.Default;
    }
}
