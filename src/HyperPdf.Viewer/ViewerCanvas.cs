// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Forms;
using HyperPdf.Core.Geometry;
using HyperPdf.Core.Layout;
using HyperPdf.Core.Presentation;
using HyperPdf.Presentation.Canvas;
using HyperPdf.Presentation.Input;
using HyperPdf.ViewModels.Dialogs;
using HyperPdf.ViewModels.Services;
using HyperPdf.ViewModels.Viewing;
using HyperPdf.Viewer.Chrome;
using HyperPdf.Windowing.Rendering;
using HyperPdf.Windowing.Windows;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Viewer;

/// <summary>
/// The page canvas of a native window. It owns the scroll offset, hands the window's input to the shared canvas state and draws each
/// frame through the window's render backend. Everything here runs on the thread that pumps the window.
/// </summary>
[DebuggerDisplay("ViewerCanvas: offset ({_offset.X}, {_offset.Y})")]
public sealed class ViewerCanvas : ICanvasHost, IDisposable
{
    /// <summary>The number of views a split window shows, which share the page area.</summary>
    private const double Halves = 2;

    /// <summary>How near to one a zoom is before the pages are drawn at their own size.</summary>
    private const double ZoomTolerance = 1e-6;

    /// <summary>The mask of the red, green and blue bits of a colour.</summary>
    private const uint ColorBits = 0x00FFFFFF;

    /// <summary>The alpha of a fully opaque colour.</summary>
    private const double OpaqueAlpha = 255;

    /// <summary>The shift that moves alpha to the top byte of a colour.</summary>
    private const int AlphaShift = 24;

    /// <summary>The half width of the line between the two views of a split document, in device pixels.</summary>
    private const double DividerWidth = 1;

    /// <summary>The width of a scrollbar at a display scale of one.</summary>
    private const double ScrollBarUnits = 14;

    /// <summary>The window.</summary>
    private readonly IPlatformWindow _window;

    /// <summary>Carries every event of the window that belongs to the pages.</summary>
    private readonly Signal<WindowEvent> _incoming = new();

    /// <summary>What joins the events of the window to the pages.</summary>
    private readonly MultipleDisposable _routing;

    /// <summary>The painter, made on the first frame and reused for every frame after it.</summary>
    private ViewerFramePainter? _painter;

    /// <summary>The click counter that tells a double click from two clicks.</summary>
    private ClickCounter _clicks;

    /// <summary>The streams of the tab shown, replaced when another tab is shown.</summary>
    private MultipleDisposable _tabStreams = [];

    /// <summary>The scroll offset in canvas units.</summary>
    private CanvasPoint _offset;

    /// <summary>The tab shown.</summary>
    private DocumentTabViewModel? _tab;

    /// <summary>The part of the window the pages are shown in, in device pixels.</summary>
    private LayoutRect _bounds;

    /// <summary>The page viewport, excluding the scrollbar gutters.</summary>
    private LayoutRect _pageBounds;

    /// <summary>How far into a scrollbar thumb the pointer is holding it, or null between drags.</summary>
    private double? _scrollGrab;

    /// <summary>Whether the held thumb is on the vertical track.</summary>
    private bool _scrollVertical;

    /// <summary>The page transition playing, or one that is not running.</summary>
    private TransitionRun _transition;

    /// <summary>How far from its place the page is drawn while a slide plays, in canvas units.</summary>
    private CanvasPoint _slide;

    /// <summary>The scroll offset the pages were last drawn at, which is where the page that is leaving was.</summary>
    private CanvasPoint _lastDrawn;

    /// <summary>The scroll offset of the page leaving while a push, cover or uncover plays.</summary>
    private CanvasPoint _leavingOffset;

    /// <summary>How far from its place the leaving page is drawn, in canvas units.</summary>
    private CanvasPoint _leavingShift;

    /// <summary>How large the new page is drawn while a fly plays, one when it is not scaled.</summary>
    private double _newZoom = 1;

    /// <summary>How large the leaving page is drawn while a fly plays, one when it is not scaled.</summary>
    private double _leavingZoom = 1;

    /// <summary>Whether the page that was shown before is drawn again this frame.</summary>
    private bool _showLeaving;

    /// <summary>Whether the page that was shown before shows through the curtain of a reveal effect.</summary>
    private bool _revealLeaving;

    /// <summary>Whether a fade is playing over the page that was shown before, which stays under the new page while it fades in.</summary>
    private bool _crossFade;

    /// <summary>The number of the presentation step the transition was started for.</summary>
    private int _transitionSequence = -1;

    /// <summary>The command the right-click menu copies selected text with, made on first use.</summary>
    private ReactiveCommand<string, RxVoid>? _copy;

    /// <summary>Whether <see cref="_bounds"/> has been read from the window.</summary>
    private bool _boundsRead;

    /// <summary>Whether the layout changed since the last frame, so a waiting scroll can be applied.</summary>
    private bool _layoutChanged;

    /// <summary>Whether a text selection is being dragged past the edge, which scrolls a little every frame.</summary>
    private bool _selectionDrag;

    /// <summary>Initializes a new instance of the <see cref="ViewerCanvas"/> class.</summary>
    /// <param name="window">The window the canvas fills.</param>
    public ViewerCanvas(IPlatformWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        _window = window;
        _routing = RouteEvents();
    }

    /// <summary>Gets what takes the window's events that belong to the pages: a new size, an expose, a scroll, the pointer and the keys.</summary>
    public IObserver<WindowEvent> Input => _incoming;

    /// <summary>Gets the shared canvas state, made on first use.</summary>
    public PageCanvasState State => field ??= new(this);

    /// <summary>Gets or sets the colours frames are drawn with.</summary>
    public ViewerColors Colors { get; set; }

    /// <summary>Gets the scroll offset in canvas units.</summary>
    public CanvasPoint Offset => _offset;

    /// <inheritdoc/>
    public bool HasScroller => true;

    /// <inheritdoc/>
    public bool IsInWindow => true;

    /// <inheritdoc/>
    public CanvasPoint ScrollOffset
    {
        get => _offset;
        set => ScrollTo(value);
    }

    /// <summary>Gets or sets the window's controls, which are drawn over the pages and leave them the middle of the window.</summary>
    public ViewerChrome? Chrome { get; set; }

    /// <summary>Gets the document pane, including its scrollbar gutters, in device pixels.</summary>
    public LayoutRect Bounds
    {
        get
        {
            if (!_boundsRead)
            {
                _ = ReadBounds();
            }

            return _bounds;
        }
    }

    /// <summary>Gets where the top left corner of the page area is inside the window, in canvas units.</summary>
    public CanvasPoint Origin
    {
        get
        {
            var scale = _window.Scale;
            return new(_bounds.X / scale, _bounds.Y / scale);
        }
    }

    /// <summary>Gets the canvas point drawn at the window's top left corner: the scroll offset moved back by the page area's origin.</summary>
    public CanvasPoint DrawOffset
    {
        get
        {
            var origin = Origin;
            return new(_offset.X - origin.X, _offset.Y - origin.Y);
        }
    }

    /// <inheritdoc/>
    public CanvasSize ViewportSize
    {
        get
        {
            if (!_boundsRead)
            {
                _ = ReadBounds();
            }

            var scale = _window.Scale;
            return new(_pageBounds.Width / scale, _pageBounds.Height / scale);
        }
    }

    /// <inheritdoc/>
    public CanvasSize ExtentSize => new(State.Layout.ExtentWidth, State.Layout.ExtentHeight);

    /// <inheritdoc/>
    public CanvasSize ScrollerSize => ViewportSize;

    /// <summary>
    /// Gets or sets the canvas of the second view of the document, which this canvas draws in the same frame, to its right. While it is set this
    /// canvas has the left half of the page area.
    /// </summary>
    internal ViewerCanvas? Neighbour { get; set; }

    /// <summary>Gets or sets the canvas of the first view, when this canvas shows the second view and so has the right half of the page area.</summary>
    internal ViewerCanvas? Partner { get; set; }

    /// <summary>Gets or sets where the pointer last was inside the window, in canvas units. Wheel zoom stays put around it.</summary>
    internal CanvasPoint PointerInWindow { get; set; }

    /// <summary>Shows a tab, or no tab.</summary>
    /// <param name="tab">The tab, or <see langword="null"/> for the empty window.</param>
    public void ShowTab(DocumentTabViewModel? tab)
    {
        if (_tab is { } old && !ReferenceEquals(old, tab))
        {
            _ = old.CanvasClient.Advance();
            old.PageTools.IsAutoScrolling = false;
        }

        _tabStreams.Dispose();
        _tabStreams = [];
        State.Render.ForgetRequest();
        _scrollGrab = null;
        _tab = tab;
        State.Tab = tab;
        State.Links.Clear();
        State.ClearSelection();
        if (tab is null)
        {
            State.UseLayout(DocumentLayout.Empty, null);
            _window.RequestFrame();
            return;
        }

        FollowTab(tab);
        var position = tab.Position;
        State.RebuildLayout();
        State.ScrollToPosition(position);
        _window.RequestFrame();
    }

    /// <summary>Handles one window event.</summary>
    /// <param name="windowEvent">The event.</param>
    public void Handle(in WindowEvent windowEvent)
    {
        switch (windowEvent.Kind)
        {
            case WindowEventKind.Resized:
                {
                    _ = ReadBounds();
                    State.RelayoutInPlace();
                    _window.RequestFrame();
                    break;
                }

            case WindowEventKind.Exposed:
                {
                    DrawFrame();
                    break;
                }

            case WindowEventKind.Scrolled:
                {
                    ViewerCanvasInput.Scroll(this, windowEvent);
                    break;
                }

            default:
                {
                    Apply(ViewerCanvasInput.Route(this, ref _clicks, windowEvent));
                    break;
                }
        }
    }

    /// <summary>Draws one frame: steps what is moving, then draws the pages and what lies over them.</summary>
    public void DrawFrame()
    {
        var moving = Prepare();
        moving |= StepTransition();
        using (var pass = _window.Backend.BeginFrame())
        {
            pass.Clear(Colors.Canvas);
            var leavingOnTop = _transition.Step.Effect == TransitionEffect.Uncover;
            if (_showLeaving && !leavingOnTop)
            {
                DrawLeaving(pass);
            }

            // A fade shows the new page more and more over the page that was shown before.
            SetFadeOpacity(pass, _transition.Progress);
            DrawPages(pass);
            SetFadeOpacity(pass, 1);

            if (_showLeaving && leavingOnTop)
            {
                DrawLeaving(pass);
            }

            DrawCurtain(pass);
            DrawScrollBars(pass);
            if (Neighbour is { } second)
            {
                moving |= second.Prepare();
                second.DrawPages(pass);
                second.DrawScrollBars(pass);
                pass.FillRect(new(second.Bounds.X - DividerWidth, second.Bounds.Y, DividerWidth + DividerWidth, second.Bounds.Height), Colors.Accent);
            }

            // The controls are opaque and drawn last, so pages that reach under the bars are covered.
            Chrome?.Draw(pass);
        }

        if (moving)
        {
            _window.RequestFrame();
        }
    }

    /// <inheritdoc/>
    public void InvalidateMeasure()
    {
        // The extent is read from the layout, so it is already current. A scroll that waited for it is applied before the next frame.
        _layoutChanged = true;
        _window.RequestFrame();
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void InvalidateVisual() => _window.RequestFrame();

    /// <inheritdoc/>
    public void UpdateLayout()
    {
        // There is no layout pass to force: the extent follows the layout as soon as it changes.
    }

    /// <inheritdoc/>
    public void PageScaleChanged(double before, double after)
    {
        // Nothing follows the page scale in the native heads.
    }

    /// <inheritdoc/>
    public void WheelZoomChanged(WheelZoomEase before, WheelZoomEase after)
    {
        if (after.IsRunning)
        {
            _window.RequestFrame();
        }
    }

    /// <inheritdoc/>
    public void SelectionDragChanged(bool dragging)
    {
        _selectionDrag = dragging;
        if (dragging)
        {
            _window.RequestFrame();
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _routing.Dispose();
        _incoming.Dispose();
        _tabStreams.Dispose();
        _copy?.Dispose();
    }

    /// <summary>Reads the page area again and lays the pages out for it, as when the window is resized or the view is split or put back whole.</summary>
    internal void Refit()
    {
        _ = ReadBounds();
        State.RelayoutInPlace();
        _window.RequestFrame();
    }

    /// <summary>Finds where a part of a page lies in the window.</summary>
    /// <param name="page">The zero based page.</param>
    /// <param name="bounds">The part of the page, in page space.</param>
    /// <returns>The part in device pixels, from the window's top left corner.</returns>
    internal LayoutRect GetWindowRect(int page, PageRect bounds)
    {
        var place = State.GetCanvasRect(page, bounds);
        var scale = _window.Scale;
        return new(((place.X - _offset.X) * scale) + _bounds.X, ((place.Y - _offset.Y) * scale) + _bounds.Y, place.Width * scale, place.Height * scale);
    }

    /// <summary>Turns a position in device pixels into canvas units inside the window.</summary>
    /// <param name="x">The x in device pixels.</param>
    /// <param name="y">The y in device pixels.</param>
    /// <returns>The position in the window, in canvas units.</returns>
    internal CanvasPoint ToWindowPoint(int x, int y)
    {
        var scale = _window.Scale;
        return new((x - _bounds.X) / scale, (y - _bounds.Y) / scale);
    }

    /// <summary>Moves the scroll offset by an amount, kept inside the document.</summary>
    /// <param name="x">The sideways amount in canvas units.</param>
    /// <param name="y">The up and down amount in canvas units.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void ScrollBy(double x, double y) => ScrollTo(new(_offset.X + x, _offset.Y + y));

    /// <summary>Keeps a thumb drag with its original pane, even when the pointer crosses the toolbar or another view.</summary>
    /// <param name="windowEvent">The pointer event.</param>
    /// <returns>Whether the drag used the event.</returns>
    internal bool ContinueScrollDrag(in WindowEvent windowEvent)
    {
        if (_scrollGrab is not { } grab)
        {
            return false;
        }

        var leftButton = (windowEvent.Buttons & ViewerButtons.Left) != 0;
        switch (windowEvent.Kind)
        {
            case WindowEventKind.PointerMoved when leftButton:
                {
                    var bar = ScrollBar(_scrollVertical);
                    if (bar.Range > 0)
                    {
                        var pointer = _scrollVertical ? windowEvent.Y : windowEvent.X;
                        var offset = bar.OffsetOf(pointer - grab);
                        ScrollTo(_scrollVertical ? _offset with { Y = offset } : _offset with { X = offset });
                    }

                    return true;
                }

            case WindowEventKind.PointerUp when leftButton:
                {
                    _scrollGrab = null;
                    return true;
                }

            case WindowEventKind.PointerLeft or WindowEventKind.PointerMoved:
                {
                    _scrollGrab = null;
                    return false;
                }

            default:
                {
                    return false;
                }
        }
    }

    /// <summary>Starts a thumb drag or scrolls by a page when the track is pressed.</summary>
    /// <param name="windowEvent">The pointer event.</param>
    /// <returns>Whether the scrollbar used the event.</returns>
    internal bool UseScrollBar(in WindowEvent windowEvent)
    {
        if (ContinueScrollDrag(windowEvent))
        {
            return true;
        }

        var hovering = windowEvent is { Kind: WindowEventKind.PointerMoved, Buttons: ViewerButtons.None };
        if ((!hovering && windowEvent.Kind != WindowEventKind.PointerDown) || _pageBounds == _bounds || _pageBounds.Contains(windowEvent.X, windowEvent.Y))
        {
            return false;
        }

        var bar = ScrollBar(vertical: windowEvent.X >= _pageBounds.Right);
        if (!bar.Track.Contains(windowEvent.X, windowEvent.Y))
        {
            return false;
        }

        _window.SetCursor(ViewerCursor.Arrow);
        if ((windowEvent.Buttons & ViewerButtons.Left) != 0)
        {
            PressScrollBar(in bar, bar.Vertical ? windowEvent.Y : windowEvent.X);
        }

        return true;
    }

    /// <summary>Keeps the pointer at its place on the thumb, or moves a page towards the pressed end of the track.</summary>
    /// <param name="bar">The scrollbar that was pressed.</param>
    /// <param name="pointer">The pointer position along the track.</param>
    private void PressScrollBar(in PageScrollBar bar, int pointer)
    {
        var thumbEnd = bar.Vertical ? bar.Thumb.Bottom : bar.Thumb.Right;
        if (pointer >= bar.ThumbStart && pointer < thumbEnd)
        {
            _scrollVertical = bar.Vertical;
            _scrollGrab = pointer - bar.ThumbStart;
            return;
        }

        var view = ViewportSize;
        var step = pointer < bar.ThumbStart ? -1 : 1;
        ScrollBy(bar.Vertical ? 0 : view.Width * step, bar.Vertical ? view.Height * step : 0);
    }

    /// <summary>Does what the canvas state asked for after an input event.</summary>
    /// <param name="effects">The effects, or <see langword="null"/> when the event was not routed.</param>
    private void Apply(InputEffects? effects)
    {
        if (effects is null)
        {
            return;
        }

        if (effects.Cursor is { } cursor)
        {
            _window.SetCursor(cursor);
        }

        if (effects.CopyText is { Length: > 0 } text)
        {
            _window.SetClipboardText(text);
        }

        if (effects.ShowContextMenu)
        {
            ShowContextMenu();
        }

        ShowChoices(effects.Choices);
    }

    /// <summary>Opens the choices of a list or drop-down field as a menu under the field.</summary>
    /// <param name="field">The field, or <see langword="null"/> when none was asked for.</param>
    private void ShowChoices(FormField? field)
    {
        if (field is null || State.Tab is not { } tab || Chrome is not { } chrome)
        {
            return;
        }

        var under = State.GetCanvasRect(field.PageIndex, field.Bounds);
        var scale = _window.Scale;
        chrome.ShowMenu([..ContextMenus.ForChoices(tab.Forms, field)], new((int)(_bounds.X + ((under.X - _offset.X) * scale)), (int)(_bounds.Y + ((under.Bottom - _offset.Y) * scale))));
    }

    /// <summary>Opens the right-click menu for what is under the pointer.</summary>
    private void ShowContextMenu()
    {
        var pointer = PointerInWindow;
        if (Chrome is not { } chrome || State.GetContextMenu(new(pointer.X + _offset.X, pointer.Y + _offset.Y), _copy ??= ReactiveCommand.Create<string>(_window.SetClipboardText)) is not { } entries)
        {
            return;
        }

        var scale = _window.Scale;
        chrome.ShowMenu(entries, new((int)(_bounds.X + (pointer.X * scale)), (int)(_bounds.Y + (pointer.Y * scale))));
    }

    /// <summary>Reads the page area and steps what is moving before a frame is drawn.</summary>
    /// <returns><see langword="true"/> when something is still moving and needs another frame.</returns>
    private bool Prepare()
    {
        if (ReadBounds())
        {
            // The page area changed size without a resize event, as when the controls are first laid out.
            State.RelayoutInPlace();
        }

        return StepMotion();
    }

    /// <summary>
    /// Starts the page transition when a new page is shown in a presentation, and works out how far a slide still has to go before the
    /// pages are drawn, so the page can be drawn that far from its place.
    /// </summary>
    /// <returns><see langword="true"/> while the effect plays, so the next frame is asked for.</returns>
    private bool StepTransition()
    {
        _slide = default;
        _showLeaving = false;
        _revealLeaving = false;
        _crossFade = false;
        _newZoom = 1;
        _leavingZoom = 1;
        if (_tab is not { IsPresenting: true } tab || tab.PagePresentation.Current is not { } step)
        {
            _transition = default;
            _transitionSequence = -1;
            return false;
        }

        if (step.Sequence != _transitionSequence)
        {
            _transitionSequence = step.Sequence;
            _leavingOffset = _lastDrawn;
            _transition = TransitionRun.Start(step, Stopwatch.GetTimestamp());
        }

        if (!_transition.IsRunning || _transition.Progress >= 1)
        {
            _transition = default;
            return false;
        }

        StepSlide(_transition.Step.Effect);
        StepReveal(_transition.Step.Effect);
        return true;
    }

    /// <summary>Works out whether the page that was shown before shows through what a reveal effect has not uncovered yet.</summary>
    /// <param name="effect">The effect playing.</param>
    private void StepReveal(TransitionEffect effect)
    {
        _revealLeaving = effect is TransitionEffect.Wipe or TransitionEffect.Split or TransitionEffect.Box or TransitionEffect.Blinds
            or TransitionEffect.Dissolve or TransitionEffect.Glitter && _leavingOffset != _offset;

        // A fade lays the new page over the page that was shown before, which stays where it was.
        _crossFade = effect == TransitionEffect.Fade && _leavingOffset != _offset;
        _showLeaving |= _crossFade;

        // The page that was shown before stays where it was while the new page is uncovered, or faded in.
        if (!_revealLeaving && !_crossFade)
        {
            return;
        }

        _leavingShift = default;
        _leavingZoom = 1;
    }

    /// <summary>Works out where the new page, and the page leaving, are drawn for the effects that move pages.</summary>
    /// <param name="effect">The effect playing.</param>
    private void StepSlide(TransitionEffect effect)
    {
        if (effect is not (TransitionEffect.Slide or TransitionEffect.Push or TransitionEffect.Cover or TransitionEffect.Uncover))
        {
            return;
        }

        var scale = _window.Scale;
        var progress = _transition.Progress;
        var direction = _transition.Step.Direction;
        var distance = TransitionTiming.GetSlideOffset(direction, progress, Bounds.Width / scale, Bounds.Height / scale);
        StepFlyZoom(effect, progress);

        // A page drawn smaller covers less of the window for the same canvas distance, so its distance is divided by the zoom to keep the
        // distance it travels on the screen: a page flying in then starts wholly outside the window, and one flying out ends wholly outside.
        // An uncover leaves the new page where it is and moves the old one away; the others bring the new page in.
        _slide = effect == TransitionEffect.Uncover ? default : new(distance.X / _newZoom, distance.Y / _newZoom);

        // The old page leaves the way the new page came, so it travels the distance the new page has already covered, the other way.
        var start = TransitionTiming.GetSlideOffset(direction, 0, Bounds.Width / scale, Bounds.Height / scale);
        _leavingShift = effect == TransitionEffect.Cover ? default : new(-start.X * progress / _leavingZoom, -start.Y * progress / _leavingZoom);
        _showLeaving = effect != TransitionEffect.Slide && _leavingOffset != _offset;
    }

    /// <summary>
    /// Works out how large the pages are drawn while a fly plays: a page flying in settles at its own size from the scale the page asked
    /// for, and one flying out ends at that scale.
    /// </summary>
    /// <param name="effect">The effect playing.</param>
    /// <param name="progress">How far it has played.</param>
    private void StepFlyZoom(TransitionEffect effect, double progress)
    {
        var flyScale = _transition.Step.Style == TransitionStyle.Fly ? _transition.Step.Scale : 1;
        _newZoom = effect == TransitionEffect.Cover ? flyScale + ((1 - flyScale) * progress) : 1;
        _leavingZoom = effect == TransitionEffect.Uncover ? 1 + ((flyScale - 1) * progress) : 1;
    }

    /// <summary>Starts drawing pages from a corner, and larger or smaller than they are about the middle of the page area, as a fly makes them.</summary>
    /// <param name="painter">The painter.</param>
    /// <param name="pass">The frame.</param>
    /// <param name="corner">The canvas point at the corner of the window.</param>
    /// <param name="zoom">How much larger the pages are drawn; one for their own size.</param>
    /// <param name="scale">The display scale.</param>
    private void StartPainter(ViewerFramePainter painter, IFramePass pass, CanvasPoint corner, double zoom, double scale)
    {
        if (Math.Abs(zoom - 1) < ZoomTolerance)
        {
            painter.Start(pass, Colors, corner, scale, Chrome?.Text);
            return;
        }

        // A point's place in the window is its canvas distance from the corner times the scale. To hold the middle still while everything
        // grows by the zoom, the corner moves by the middle's distance divided by the new scale.
        var shift = (1 - zoom) / (scale * zoom);
        var middle = new CanvasPoint(_bounds.X + (_bounds.Width / Halves), _bounds.Y + (_bounds.Height / Halves));
        painter.Start(pass, Colors, new(corner.X - (middle.X * shift), corner.Y - (middle.Y * shift)), scale * zoom, Chrome?.Text);
    }

    /// <summary>Sets the opacity the pages are drawn at while a fade lays the new page over the one before. Without a fade, the pages are drawn as they are.</summary>
    /// <param name="pass">The frame.</param>
    /// <param name="opacity">The opacity, from 0 to 1.</param>
    private void SetFadeOpacity(IFramePass pass, double opacity)
    {
        if (_crossFade)
        {
            pass.SetOpacity(opacity);
        }
    }

    /// <summary>Draws the page that was shown before again, where it was, for a push, cover or uncover. Its tiles are already drawn, so this costs only the placing.</summary>
    /// <param name="pass">The frame.</param>
    private void DrawLeaving(IFramePass pass)
    {
        if (_tab is not { } tab || tab.TryGetDocument() is not { } document || State.Layout.PageCount == 0)
        {
            return;
        }

        var view = ViewportSize;
        var area = new LayoutRect(_leavingOffset.X, _leavingOffset.Y, view.Width, view.Height);
        var scale = _window.Scale;

        // The page leaving is drawn from the generation of the pages that are staying. Asking for one for its own view would advance it every
        // frame, since the view differs from the new page's, and the tiles requested for the new page would be dropped as out of date.
        var frame = new FrameContext(tab, document, tab.RenderHub, area, scale, tab.CanvasClient.Generation);
        var painter = _painter ??= new(State);
        var origin = Origin;
        StartPainter(painter, pass, new(_leavingOffset.X - origin.X - _leavingShift.X, _leavingOffset.Y - origin.Y - _leavingShift.Y), _leavingZoom, scale);
        State.DrawPages(painter, frame);
        painter.Finish();
    }

    /// <summary>Covers the part of the page a reveal effect has not uncovered yet, in the colour behind the pages.</summary>
    /// <param name="pass">The frame.</param>
    private void DrawCurtain(IFramePass pass)
    {
        // A fade with a page to fade over is drawn at its opacity, so nothing covers it.
        if (!_transition.IsRunning || _crossFade)
        {
            return;
        }

        Span<LayoutRect> covered = stackalloc LayoutRect[TransitionCurtain.MaxRectangles];
        var count = TransitionCurtain.GetRectangles(_transition, Bounds, covered, out var opacity);

        // Where the curtain still covers the page, the page that was shown before shows through: it is drawn again, limited to each covered
        // rectangle. A fade is not a curtain that moves, and covers the whole area with less and less colour, so it keeps the colour.
        if (_revealLeaving && opacity >= 1)
        {
            for (var i = 0; i < count; i++)
            {
                pass.SetClip(covered[i]);
                DrawLeaving(pass);
            }

            pass.ClearClip();
            return;
        }

        var color = (Colors.Canvas & ColorBits) | ((uint)Math.Round(Math.Clamp(opacity, 0, 1) * OpaqueAlpha) << AlphaShift);
        for (var i = 0; i < count; i++)
        {
            pass.FillRect(covered[i], color);
        }
    }

    /// <summary>Draws the pages of the tab shown, and what lies over them, into a frame.</summary>
    /// <param name="pass">The frame.</param>
    private void DrawPages(IFramePass pass)
    {
        if (_tab is not { } tab || tab.TryGetDocument() is not { } document || State.Layout.PageCount == 0)
        {
            return;
        }

        var view = ViewportSize;
        var area = new LayoutRect(_offset.X, _offset.Y, view.Width, view.Height);
        var scale = _window.Scale;
        var frame = new FrameContext(tab, document, tab.RenderHub, area, scale, State.GetRenderGeneration(tab, document, area, scale));
        var painter = _painter ??= new(State);

        // A sliding page is drawn that far from its place, so the canvas point at the corner is that far the other way.
        var corner = DrawOffset;
        if (_pageBounds != _bounds)
        {
            pass.SetClip(_pageBounds);
        }

        StartPainter(painter, pass, new(corner.X - _slide.X, corner.Y - _slide.Y), _newZoom, scale);
        State.DrawPages(painter, frame);
        State.DrawMarks(painter, tab, area);
        State.DrawAnnotationOverlay(painter, tab, area);
        State.DrawLayoutGuides(painter, tab, area);
        State.DrawRegions(painter, tab, area);
        State.DrawMeasurement(painter, tab);
        State.DrawArea(painter);
        State.DrawCaret(painter, tab);
        painter.Finish();
        if (_pageBounds != _bounds)
        {
            pass.ClearClip();
        }

        _lastDrawn = _offset;
    }

    /// <summary>Draws the scrollbars for the axes with content outside the view.</summary>
    /// <param name="pass">The frame.</param>
    private void DrawScrollBars(IFramePass pass)
    {
        if (_pageBounds == _bounds || Chrome is not { } chrome)
        {
            return;
        }

        var theme = chrome.Theme;
        ScrollBar(vertical: true).Draw(pass, in theme);
        ScrollBar(vertical: false).Draw(pass, in theme);
    }

    /// <summary>Gets the track and thumb for one axis of this pane.</summary>
    /// <param name="vertical">Whether the scrollbar is vertical.</param>
    /// <returns>The scrollbar geometry.</returns>
    private PageScrollBar ScrollBar(bool vertical)
    {
        var page = _pageBounds;
        var extent = ExtentSize;
        var view = ViewportSize;
        return vertical
            ? PageScrollBar.For(new(page.Right, page.Y, _bounds.Right - page.Right, page.Height), view.Height, extent.Height, _offset.Y, vertical)
            : PageScrollBar.For(new(page.X, page.Bottom, page.Width, _bounds.Bottom - page.Bottom), view.Width, extent.Width, _offset.X, vertical);
    }

    /// <summary>Takes the share of the page area this canvas has when the view is split.</summary>
    /// <param name="whole">The whole page area.</param>
    /// <returns>The left half for the first view, the right half for the second, and the whole area when the view is not split.</returns>
    private LayoutRect Share(in LayoutRect whole)
    {
        var half = Math.Floor(whole.Width / Halves);
        if (Neighbour is not null)
        {
            return whole with { Width = half };
        }

        return Partner is not null ? whole with { X = whole.X + half, Width = whole.Width - half } : whole;
    }

    /// <summary>Reads the part of the window left for the pages.</summary>
    /// <returns><see langword="true"/> when it changed.</returns>
    private bool ReadBounds()
    {
        var size = _window.ClientSize;
        var bounds = Share(Chrome?.CanvasBounds ?? new LayoutRect(0, 0, size.Width, size.Height));
        var gutter = Math.Max(1, Math.Round(ScrollBarUnits * _window.Scale));
        var page = Chrome is not null && _tab is { IsLoaded: true, ShowsChrome: true } && bounds.Width > gutter && bounds.Height > gutter
            ? bounds with { Width = bounds.Width - gutter, Height = bounds.Height - gutter }
            : bounds;
        var changed = _boundsRead && (bounds != _bounds || page != _pageBounds);
        _bounds = bounds;
        _pageBounds = page;
        _boundsRead = true;
        return changed;
    }

    /// <summary>Follows the streams of the tab shown.</summary>
    /// <param name="tab">The tab.</param>
    private void FollowTab(DocumentTabViewModel tab)
    {
        _tabStreams.Add(tab.CanvasRedraws.SubscribeSafe(_ => _window.RequestFrame(), ErrorTrace.Write));
        _tabStreams.Add(tab.MarkRedraws.SubscribeSafe(_ => _window.RequestFrame(), ErrorTrace.Write));
        _tabStreams.Add(tab.LayoutSettingsChanges.SubscribeSafe(_ => State.RelayoutForSettings(), ErrorTrace.Write));
        _tabStreams.Add(tab.Destinations.SubscribeSafe(State.ScrollTo, ErrorTrace.Write));
        _tabStreams.Add(tab.PageReads.SubscribeSafe(_ => ReadPagesAgain(), ErrorTrace.Write));
        _tabStreams.Add(tab.SelectionUses.SubscribeSafe(_ => State.ClearSelection(), ErrorTrace.Write));
        _tabStreams.Add(tab.CaretModeStarts.SubscribeSafe(State.StartCaret, ErrorTrace.Write));
        _tabStreams.Add(tab.PageToolChanges.SubscribeSafe(_ => ShowPageTool(), ErrorTrace.Write));
        _tabStreams.Add(tab.RenderHub.PreviewsArrived.SubscribeSafe(_ => _window.RequestFrame(), ErrorTrace.Write));
    }

    /// <summary>Lays the pages out again after the document's pages were read again.</summary>
    private void ReadPagesAgain()
    {
        State.Links.Clear();
        State.ClearSelection();
        State.RelayoutAfterPagesChange();
    }

    /// <summary>Shows the pointer of the page tool that was chosen.</summary>
    private void ShowPageTool()
    {
        State.Tools.AreaDragging = false;
        _window.SetCursor(State.GetToolCursor());
        _window.RequestFrame();
    }

    /// <summary>Steps the zoom ease, a dragged selection and a waiting scroll.</summary>
    /// <returns><see langword="true"/> when something is still moving and needs another frame.</returns>
    private bool StepMotion()
    {
        if (_layoutChanged)
        {
            _layoutChanged = false;
            State.ApplyPendingScroll();
            ScrollTo(_offset);
        }

        var moving = State.IsZoomEasing;
        if (moving)
        {
            State.StepZoom(State.WheelZoom);
        }

        if (_selectionDrag)
        {
            _ = State.StepSelectionDrag();
            moving = true;
        }

        return moving;
    }

    /// <summary>Sets the scroll offset, kept inside the document, and reports the new position when it moved.</summary>
    /// <param name="wanted">The offset asked for, in canvas units.</param>
    private void ScrollTo(CanvasPoint wanted)
    {
        var view = ViewportSize;
        var clamped = new CanvasPoint(
            Math.Clamp(wanted.X, 0, Math.Max(0, State.Layout.ExtentWidth - view.Width)),
            Math.Clamp(wanted.Y, 0, Math.Max(0, State.Layout.ExtentHeight - view.Height)));
        if (clamped == _offset)
        {
            return;
        }

        _offset = clamped;
        _window.RequestFrame();
        if (State.PendingScroll is null)
        {
            State.ReportPosition();
        }
    }

    /// <summary>
    /// Joins the events of the window to the pages, one stream for each kind of event: a new size lays the pages out again, an expose draws
    /// a frame, a scroll moves the pages, and the pointer and the keys go to the shared canvas state.
    /// </summary>
    /// <returns>What ends the joins.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private MultipleDisposable RouteEvents() => new(
        _incoming.WhereEventKind(WindowEventKind.Resized).SubscribeSafe(_ => Refit(), ErrorTrace.Write),
        _incoming.WhereEventKind(WindowEventKind.Exposed).SubscribeSafe(_ => DrawFrame(), ErrorTrace.Write),
        _incoming.WhereEventKind(WindowEventKind.Scrolled).SubscribeSafe(windowEvent => ViewerCanvasInput.Scroll(this, windowEvent), ErrorTrace.Write),
        _incoming.Where(static windowEvent => windowEvent.Kind is not (WindowEventKind.Resized or WindowEventKind.Exposed or WindowEventKind.Scrolled))
            .SubscribeSafe(windowEvent => Apply(ViewerCanvasInput.Route(this, ref _clicks, windowEvent)), ErrorTrace.Write));
}
