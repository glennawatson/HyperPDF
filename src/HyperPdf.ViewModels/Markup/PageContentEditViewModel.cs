// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using HyperPdf.Core;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPdf.ViewModels.Viewing;
using HyperPdfLibrary;
using HyperPresentation.Core.Reactive;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.SourceGenerators;

namespace HyperPdf.ViewModels.Markup;

/// <summary>
/// Edit mode: the text, pictures and drawings a page is made of are pointed at, picked, moved, retyped and removed on the
/// page itself, with each edit written to the document straight away and undone with the document's undo.
/// </summary>
[DebuggerDisplay("PageContentEditViewModel: editing {IsEditing}, picked {Selected}")]
public sealed partial class PageContentEditViewModel : ReactiveObject, IDisposable
{
    /// <summary>How far the pointer must go, in points, for a press on the picked object to count as a drag and not a click.</summary>
    private const float DragThreshold = 3;

    /// <summary>How many times a page is read after an edit before the read is given up on.</summary>
    private const int ReadAttempts = 3;

    /// <summary>The version text of a PDF 2.0 file.</summary>
    private const string Pdf20 = "2.0";

    /// <summary>The percent that means fully solid.</summary>
    private const int WholePercent = 100;

    /// <summary>A quarter turn in degrees.</summary>
    private const float QuarterTurn = 90F;

    /// <summary>How much larger a step of making an object larger is.</summary>
    private const float GrowFactor = 1.1F;

    /// <summary>Owns the lifetime source and the subscriptions.</summary>
    private readonly MultipleDisposable _subscriptions = [];

    /// <summary>The pages being read now, so a page is read once while the pointer moves over it. Each ends when its read does.</summary>
    private readonly Dictionary<int, Signal<RxVoid>> _loading = [];

    /// <summary>The page a drag began on, or -1 when none is in progress.</summary>
    private int _dragPage = -1;

    /// <summary>The dashes chosen for the lines of picked objects, kept so a change of the ends or corners keeps them.</summary>
    private PageLineDash _lineDash;

    /// <summary>The ends chosen for the lines of picked objects.</summary>
    private PageLineCap _lineCap;

    /// <summary>The corners chosen for the lines of picked objects.</summary>
    private PageLineJoin _lineJoin;

    /// <summary>Where the drag began, in page space.</summary>
    private PagePoint _dragStart;

    /// <summary>Initializes a new instance of the <see cref="PageContentEditViewModel"/> class.</summary>
    /// <param name="owner">The tab holding the document.</param>
    public PageContentEditViewModel(DocumentTabViewModel owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        Owner = owner;
        var lifetime = new CancellationDisposable();
        Lifetime = lifetime.Token;
        _subscriptions.Add(lifetime);

        _subscriptions.Add(TabTasks.Follow(owner, TabTask.Edit, this.WhenChanged(static edit => edit.IsEditing)));

        // Reordering, deleting or undoing pages, or reopening the file, can leave what was read and picked pointing at the wrong thing.
        // WhenChanged repeats a value when the tab raises a change for something else, which must not drop a pick that is still right.
        _subscriptions.Add(owner.WhenChanged(static tab => tab.LayoutVersion).DistinctUntilChanged().Skip(1).SubscribeSafe(_ => Forget(), ErrorTrace.Write));
    }

    /// <summary>Gets a value indicating whether Edit mode is on.</summary>
    [Reactive]
    public partial bool IsEditing { get; private set; }

    /// <summary>Gets the object under the pointer, or <see langword="null"/>.</summary>
    [Reactive]
    public partial PageObjectPick? Hovered { get; internal set; }

    /// <summary>Gets the object picked to move, retype or remove, or <see langword="null"/>.</summary>
    [Reactive]
    public partial PageObjectPick? Selected { get; internal set; }

    /// <summary>Gets the object whose text is being retyped on the page, or <see langword="null"/>.</summary>
    [Reactive]
    public partial PageObjectPick? TextEdit { get; internal set; }

    /// <summary>Gets or sets the text typed in the page editor.</summary>
    [Reactive]
    public partial string EditingText { get; set; } = string.Empty;

    /// <summary>Gets a number that changes when the outlines drawn over the pages change, so they are drawn again.</summary>
    [Reactive]
    public partial int MarksVersion { get; internal set; }

    /// <summary>Gets how far the picked object has been dragged so far, in page space, so its outline follows the pointer.</summary>
    [Reactive]
    public partial PagePoint DragDelta { get; private set; }

    /// <summary>Gets the page a drag is on, or -1.</summary>
    public int DragPage => _dragPage;

    /// <summary>Gets what Edit mode last did or found, in plain words, for the status line and screen readers.</summary>
    [Reactive]
    public partial string Status { get; internal set; } = string.Empty;

    /// <summary>Gets a value indicating whether the open document can be edited this way.</summary>
    public bool IsAvailable => Owner.IsLoaded && Editor is not null;

    /// <summary>Gets or sets the font family new text is set in.</summary>
    [Reactive]
    public partial PageTextFamily NewTextFamily { get; set; }

    /// <summary>Gets or sets a value indicating whether new text is bold.</summary>
    [Reactive]
    public partial bool NewTextBold { get; set; }

    /// <summary>Gets or sets a value indicating whether new text is italic.</summary>
    [Reactive]
    public partial bool NewTextItalic { get; set; }

    /// <summary>Gets the object that was copied, or <see langword="null"/> when nothing was.</summary>
    [Reactive]
    public partial PageObjectPick? Clipboard { get; internal set; }

    /// <summary>Gets the objects picked besides <see cref="Selected"/>, all on the same page as it.</summary>
    [Reactive]
    public partial PageObjectPick[] Group { get; internal set; } = [];

    /// <summary>Gets how many objects are picked.</summary>
    public int PickedCount => Selected is null ? 0 : Group.Length + 1;

    /// <summary>Gets the interaction that opens a file in the program the system uses for it; the output is whether a program accepted it.</summary>
    public Interaction<string, bool> ExternalEditInteraction { get; } = new();

    /// <summary>Gets the interaction that asks for the target of a link; the output is the words typed, or <see langword="null"/> when the question is given up.</summary>
    public Interaction<TextPrompt, string?> LinkPromptInteraction { get; } = new();

    /// <summary>Gets how the picked object is painted, or the default when nothing is picked.</summary>
    [Reactive]
    public partial PageObjectStyle Style { get; internal set; }

    /// <summary>Gets the box the picked object will have when a resize ends, so its outline follows the pointer; empty when no resize is going.</summary>
    [Reactive]
    public partial PageRect ResizeBounds { get; internal set; }

    /// <summary>Gets a value indicating whether a handle is being dragged.</summary>
    public bool IsResizing => ResizeHandle != PageObjectHandle.None;

    /// <summary>Gets the tab holding the document.</summary>
    internal DocumentTabViewModel Owner { get; }

    /// <summary>Gets cancelled when the tab closes.</summary>
    internal CancellationToken Lifetime { get; }

    /// <summary>Gets the objects read for each page, until the document's pages change.</summary>
    internal Dictionary<int, PageObjectInfo[]> Pages { get; } = [];

    /// <summary>Gets the page editor of the open document.</summary>
    internal IPageContentEditor? Editor => DocumentFeature<IPageContentEditor>.Get(Owner.TryGetDocument());

    /// <summary>Gets the clock the watch limit is measured with.</summary>
    internal TimeProvider OutsideClock { get; } = TimeProvider.System;

    /// <summary>Gets or sets the paragraph being retyped, or <see langword="null"/> when a single line is.</summary>
    internal ParagraphRetype? Paragraph { get; set; }

    /// <summary>Gets or sets the handle being dragged, or <see cref="PageObjectHandle.None"/>.</summary>
    internal PageObjectHandle ResizeHandle { get; set; }

    /// <summary>Gets or sets the box of the picked object when the resize began.</summary>
    internal PageRect ResizeFrom { get; set; }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _subscriptions.Dispose();

    /// <summary>Points at the object under a point, reading the page first when it has not been read.</summary>
    /// <param name="page">The page, or -1 when the pointer is not over one.</param>
    /// <param name="point">The point in page space.</param>
    public void HoverAt(int page, PagePoint point)
    {
        if (!IsEditing || page < 0)
        {
            Unhover();
            return;
        }

        if (!Pages.TryGetValue(page, out var objects))
        {
            Track(Load(page));
            Unhover();
            return;
        }

        var found = PageObjectHits.Find(objects, point);
        if (found < 0)
        {
            Unhover();
            return;
        }

        // The pointer moves often, so the same object under it is left alone rather than picked again.
        if (Hovered is { } current && current.Page == page && current.Object.Index == objects[found].Index)
        {
            return;
        }

        Hovered = new(page, objects[found]);
        MarksVersion++;
    }

    /// <summary>Picks the object under a point.</summary>
    /// <param name="page">The page pressed.</param>
    /// <param name="point">The point pressed in page space.</param>
    /// <param name="doubleClick">Whether the press was a double-click, which also starts retyping a text object.</param>
    /// <returns>A cold signal that ends once the page has been read and the pick made.</returns>
    public IObservable<RxVoid> Press(int page, PagePoint point, bool doubleClick)
    {
        if (!IsEditing || page < 0)
        {
            return Signal.Return(RxVoid.Default);
        }

        CommitText();
        return Load(page).Select(_ => Pressed(page, point, doubleClick));
    }

    /// <summary>Starts work that has no one to wait for it, and ends it when the view model does.</summary>
    /// <param name="work">The work.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Track(IObservable<RxVoid> work) =>
        _subscriptions.Add(work.SubscribeSafe(static _ => { }, ErrorTrace.Write));

    /// <summary>Starts dragging the picked object, when the press is on it.</summary>
    /// <param name="page">The page pressed.</param>
    /// <param name="point">The press in page space.</param>
    /// <returns><see langword="true"/> when a drag began.</returns>
    public bool BeginDrag(int page, PagePoint point)
    {
        if (!IsEditing || TextEdit is not null || !this.IsOverPicked(page, point))
        {
            return false;
        }

        _dragPage = page;
        _dragStart = point;
        DragDelta = default;
        return true;
    }

    /// <summary>Moves the outline of the dragged object with the pointer.</summary>
    /// <param name="point">The pointer in page space, on the page the drag began on.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void DragTo(PagePoint point) => DragTo(point, 1F);

    /// <summary>Moves the outline and snaps it within the same screen distance at every zoom.</summary>
    /// <param name="point">The pointer position on the page.</param>
    /// <param name="pixelsPerPoint">The current page's scale on screen.</param>
    public void DragTo(PagePoint point, double pixelsPerPoint)
    {
        if (_dragPage < 0)
        {
            return;
        }

        var delta = new PagePoint(point.X - _dragStart.X, point.Y - _dragStart.Y);
        DragDelta = Owner.GuidesIfMade is { } guides && (guides.SnapToGrid || guides.SnapToGuides) && Selected is { } selected
            && MathF.Abs(delta.X) + MathF.Abs(delta.Y) > DragThreshold
            ? guides.Snap(_dragPage, selected.Object.Bounds, delta, pixelsPerPoint)
            : delta;
        MarksVersion++;
    }

    /// <summary>Ends a drag, writing the move to the page when the pointer went far enough to mean it.</summary>
    /// <returns><see langword="true"/> when a drag was in progress.</returns>
    public bool EndDrag()
    {
        if (_dragPage < 0)
        {
            return false;
        }

        var delta = DragDelta;
        _dragPage = -1;
        DragDelta = default;
        MarksVersion++;
        if (MathF.Abs(delta.X) + MathF.Abs(delta.Y) > DragThreshold)
        {
            _ = MoveSelected(delta.X, delta.Y);
        }

        return true;
    }

    /// <summary>Starts retyping the picked text on the page.</summary>
    /// <returns><see langword="true"/> when a text object is picked.</returns>
    public bool BeginTextEdit()
    {
        if (Selected is not { Object.Kind: PageObjectKind.Text } picked)
        {
            return false;
        }

        Paragraph = null;
        EditingText = picked.Object.Text;
        TextEdit = picked;
        MarksVersion++;
        return true;
    }

    /// <summary>Writes the retyped text to the page, when it changed.</summary>
    public void CommitText()
    {
        if (TextEdit is not { } edit)
        {
            return;
        }

        var text = EditingText;
        var paragraph = Paragraph;
        Paragraph = null;
        TextEdit = null;
        MarksVersion++;
        if (paragraph is not null)
        {
            this.CommitParagraph(edit, paragraph, text);
        }
        else if (text != edit.Object.Text)
        {
            Track(Edit(edit, _ => Required.Value(Editor).ReplaceText(edit.Page, edit.Object.Index, text), edit.Object.Bounds, UiText.Get("Changed the text.")));
        }
    }

    /// <summary>Drops the retyped text without writing it.</summary>
    public void CancelText()
    {
        if (TextEdit is null)
        {
            return;
        }

        Paragraph = null;
        TextEdit = null;
        MarksVersion++;
    }

    /// <summary>Moves the picked object.</summary>
    /// <param name="deltaX">How far to move right, in page space points.</param>
    /// <param name="deltaY">How far to move down, in page space points.</param>
    /// <returns><see langword="true"/> when an object is picked, so the key that asked is used.</returns>
    public bool MoveSelected(float deltaX, float deltaY)
    {
        if (this.MoveGroup(deltaX, deltaY))
        {
            return true;
        }

        if (!IsEditing || TextEdit is not null || Selected is not { } picked)
        {
            return false;
        }

        var bounds =picked.Object.Bounds with { Left = picked.Object.Bounds.Left + deltaX, Top = picked.Object.Bounds.Top + deltaY };
        Track(Edit(picked, _ => Required.Value(Editor).Move(picked.Page, picked.Object.Index, deltaX, deltaY), bounds, UiText.Get("Moved.")));
        return true;
    }

    /// <summary>Removes the picked object.</summary>
    /// <returns><see langword="true"/> when an object is picked, so the key that asked is used.</returns>
    public bool DeleteSelected()
    {
        if (this.DeleteGroup())
        {
            return true;
        }

        if (!IsEditing || TextEdit is not null || Selected is not { } picked)
        {
            return false;
        }

        Track(Edit(picked, _ => Required.Value(Editor).Delete(picked.Page, picked.Object.Index), default, UiText.Get("Removed.")));
        return true;
    }

    /// <summary>Lets go of the picked object, or leaves Edit mode when nothing is picked.</summary>
    /// <returns><see langword="true"/> when the key that asked is used.</returns>
    public bool Escape()
    {
        if (!IsEditing)
        {
            return false;
        }

        if (TextEdit is not null)
        {
            CancelText();
        }
        else if (Selected is not null)
        {
            Select(null);
        }
        else
        {
            LeaveEditing();
        }

        MarksVersion++;
        return true;
    }

    /// <summary>Picks every object on a page.</summary>
    /// <param name="page">The page.</param>
    /// <returns>A cold signal that ends once the page has been read and the objects picked.</returns>
    public IObservable<RxVoid> PickEveryObject(int page)
    {
        if (!IsEditing || page < 0)
        {
            return Signal.Return(RxVoid.Default);
        }

        CommitText();
        return Load(page).Select(_ => this.PickedEvery(page));
    }

    /// <summary>Leaves Edit mode, keeping the text being retyped, when it is on.</summary>
    internal void EndEditing()
    {
        if (!IsEditing)
        {
            return;
        }

        CommitText();
        Forget();
        LeaveEditing();
    }

    /// <summary>Gets the object at a point from what was read of the page, and starts reading the page when it has not been read.</summary>
    /// <param name="page">The page.</param>
    /// <param name="point">The point in page space.</param>
    /// <returns>The object, or <see langword="null"/>.</returns>
    internal PageObjectPick? Pick(int page, PagePoint point)
    {
        if (!Pages.TryGetValue(page, out var objects))
        {
            Track(Load(page));
            return null;
        }

        var found = PageObjectHits.Find(objects, point);
        return found < 0 ? null : new(page, objects[found]);
    }

    /// <summary>Reads what a page is made of, unless that was done already.</summary>
    /// <param name="page">The page.</param>
    /// <returns>A signal that ends when the page is read. A press right after the pointer moved onto the page waits for the read the move started.</returns>
    internal IObservable<RxVoid> Load(int page)
    {
        if (Pages.ContainsKey(page) || Editor is not { } editor)
        {
            return Signal.Return(RxVoid.Default);
        }

        if (_loading.TryGetValue(page, out var running))
        {
            return Waiting(running);
        }

        var finished = new Signal<RxVoid>();
        _loading[page] = finished;
        Track(ReadPage(page, editor).Finally(() => FinishLoad(page, finished)));

        // A read that ended at once is already forgotten, and a finished read is never waited for.
        return _loading.ContainsKey(page) ? Waiting(finished) : Signal.Return(RxVoid.Default);
    }

    /// <summary>Picks an object, or nothing, and says what it is.</summary>
    /// <param name="pick">The object.</param>
    internal void Select(PageObjectPick? pick)
    {
        Selected = pick;
        Group = [];
        Track(this.LoadStyle());
        Status = pick is null ? UiText.Get("Nothing picked.") : UiText.Format("Picked {0}.", Describe(pick.Object));
        MarksVersion++;
    }

    /// <summary>Runs one edit, then reads the page again and picks the object where it should now be.</summary>
    /// <param name="picked">The object being changed.</param>
    /// <param name="edit">The change, given where the object should end up.</param>
    /// <param name="expected">Where the object's box should be afterwards.</param>
    /// <param name="done">What to say once the edit is made.</param>
    /// <returns>A cold signal that ends when the page is read again.</returns>
    internal IObservable<RxVoid> Edit(PageObjectPick picked, Func<PageRect, IObservable<RxVoid>> edit, PageRect expected, string done) =>
        Editor is null
            ? Signal.Return(RxVoid.Default)
            : Call(edit(expected))
                .SwitchMap(_ => ReadAgain(picked, expected))
                .Select(again => Edited(picked, again, done))
                .Catch<RxVoid, Exception>(EditFailed);

    /// <summary>Calls the page editor on the pool and brings the answer back to the interface thread.</summary>
    /// <param name="call">The library call.</param>
    /// <returns>A cold signal that ends once the call is done.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal IObservable<RxVoid> Call(IObservable<RxVoid> call) =>
        call
            .TakeUntil(Lifetime)
            .SubscribeOn(TaskPoolSequencer.Default)
            .ObserveOn(RxSchedulers.MainThreadScheduler);

    /// <summary>Reads a page again from the library, forgetting what was read before.</summary>
    /// <param name="page">The page.</param>
    /// <returns>A cold signal that ends when the page is read.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal IObservable<RxVoid> Reread(int page) =>
        Signal.Defer(() =>
        {
            _ = Pages.Remove(page);
            return Load(page);
        });

    /// <summary>Says why an edit failed, or passes on a failure that is not expected.</summary>
    /// <param name="error">The failure.</param>
    /// <returns>A signal that ends for an expected failure, or fails with the same error.</returns>
    internal IObservable<RxVoid> EditFailed(Exception error)
    {
        if (error is OperationCanceledException && Lifetime.IsCancellationRequested)
        {
            return Signal.Return(RxVoid.Default);
        }

        if (!IsEditFailure(error))
        {
            return Signal.Throw<RxVoid>(error);
        }

        Owner.SetNotice(LocalizedMessage.Literal($"{UiText.Get("Could not edit the page.")} {error.Message}"));
        return Signal.Return(RxVoid.Default);
    }

    /// <summary>Names an object for the status line: its kind, and its words when it is text.</summary>
    /// <param name="info">The object.</param>
    /// <returns>The description.</returns>
    private static string Describe(in PageObjectInfo info) => info.Kind switch
    {
        PageObjectKind.Text => UiText.Format("text “{0}”", info.Text),
        PageObjectKind.Image => UiText.Get("picture"),
        PageObjectKind.Drawing => UiText.Get("drawing"),
        _ => UiText.Get("object"),
    };

    /// <summary>Waits for a page read to end, whether it ends before or after the wait begins.</summary>
    /// <param name="finished">What the read ends.</param>
    /// <returns>A signal that gives one value when the read has ended.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IObservable<RxVoid> Waiting(Signal<RxVoid> finished) =>
        finished.Count().Select(static _ => RxVoid.Default);

    /// <summary>Tells whether a failure is one an edit reports to the reader rather than a bug.</summary>
    /// <param name="error">The failure.</param>
    /// <returns><see langword="true"/> for a file, parser or argument failure.</returns>
    private static bool IsEditFailure(Exception error) =>
        error is PdfException or InvalidDataException or IOException or InvalidOperationException or ArgumentOutOfRangeException;

    /// <summary>Turns Edit mode on or off.</summary>
    [ReactiveCommand]
    private void ToggleEditing()
    {
        if (IsEditing)
        {
            EndEditing();
            return;
        }

        if (!IsAvailable)
        {
            Owner.SetNotice(LocalizedMessage.Get(UiText, "This document cannot be edited on the page."));
            return;
        }

        IsEditing = true;
        Status = $"{UiText.Get("Edit mode is on. Click text or a picture on the page to pick it. Double-click text to retype it.")} {VersionNote()}";
        MarksVersion++;
    }

    /// <summary>Says which PDF version the file is and what saving the edits will write, so the PDF 2.0 default is never a surprise.</summary>
    /// <returns>The sentence.</returns>
    private string VersionNote() => Owner.Source.Metadata?.FormatVersion is { Length: > 0 } version && version != Pdf20
        ? UiText.Format("This file is PDF {0}. Saving your changes writes PDF 2.0 when the file allows it.", version)
        : UiText.Get("Saving your changes writes a PDF 2.0 file.");

    /// <summary>Starts retyping the picked text from a menu or the keyboard.</summary>
    [ReactiveCommand]
    private void EditPickedText() => _ = BeginTextEdit();

    /// <summary>Removes the picked object from a menu.</summary>
    [ReactiveCommand]
    private void RemovePicked() => _ = DeleteSelected();

    /// <summary>Clears the object under the pointer, when there is one.</summary>
    private void Unhover()
    {
        if (Hovered is null)
        {
            return;
        }

        Hovered = null;
        MarksVersion++;
    }

    /// <summary>Tells those waiting for a page that it was read, and forgets the read.</summary>
    /// <param name="page">The page.</param>
    /// <param name="finished">What those waiting for the page listen to.</param>
    private void FinishLoad(int page, Signal<RxVoid> finished)
    {
        _ = _loading.Remove(page);
        finished.OnNext(RxVoid.Default);
        finished.OnCompleted();
    }

    /// <summary>Reads a page's objects on the pool and keeps them until the document's pages change.</summary>
    /// <param name="page">The page.</param>
    /// <param name="editor">The page editor.</param>
    /// <returns>A cold signal that ends when the page is read.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<RxVoid> ReadPage(int page, IPageContentEditor editor) =>
        editor.ReadObjects(page)
            .TakeUntil(Lifetime)
            .SubscribeOn(TaskPoolSequencer.Default)
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Select(objects => PageRead(page, objects))
            .Catch<RxVoid, Exception>(ReadFailed);

    /// <summary>Keeps the objects read from a page.</summary>
    /// <param name="page">The page.</param>
    /// <param name="objects">What the page is made of.</param>
    /// <returns>The completion value.</returns>
    private RxVoid PageRead(int page, PageObjectInfo[] objects)
    {
        Pages[page] = objects;
        MarksVersion++;
        return RxVoid.Default;
    }

    /// <summary>Says why a page could not be read, or passes on a failure that is not expected.</summary>
    /// <param name="error">The failure.</param>
    /// <returns>A signal that ends for an expected failure, or fails with the same error.</returns>
    private IObservable<RxVoid> ReadFailed(Exception error)
    {
        if (error is OperationCanceledException && Lifetime.IsCancellationRequested)
        {
            return Signal.Return(RxVoid.Default);
        }

        if (!IsEditFailure(error))
        {
            return Signal.Throw<RxVoid>(error);
        }

        Status = UiText.Format("Could not read the page for editing: {0}", error.Message);
        return Signal.Return(RxVoid.Default);
    }

    /// <summary>Makes the pick a press asked for once its page is read.</summary>
    /// <param name="page">The page pressed.</param>
    /// <param name="point">The point pressed in page space.</param>
    /// <param name="doubleClick">Whether the press was a double-click.</param>
    /// <returns>The completion value.</returns>
    private RxVoid Pressed(int page, PagePoint point, bool doubleClick)
    {
        Select(Pick(page, point));
        if (doubleClick)
        {
            _ = BeginTextEdit();
        }

        return RxVoid.Default;
    }

    /// <summary>Picks the edited object where it should now be and says what was done.</summary>
    /// <param name="picked">The object that was changed.</param>
    /// <param name="again">The index of the object in the page's objects, or -1 when it is gone.</param>
    /// <param name="done">What to say.</param>
    /// <returns>The completion value.</returns>
    private RxVoid Edited(PageObjectPick picked, int again, string done)
    {
        Selected = again < 0 ? null : new(picked.Page, Pages[picked.Page][again]);
        Group = [];
        Track(this.LoadStyle());
        Hovered = null;
        Owner.ReportPageChange(picked.Page);
        Status = done;
        MarksVersion++;
        return RxVoid.Default;
    }

    /// <summary>
    /// Reads a page again after an edit and finds the edited object in it. A read that fails, or that does not list an object which should still be
    /// there, is tried again, since the page has been seen right on a later read.
    /// </summary>
    /// <param name="picked">The object that was edited.</param>
    /// <param name="expected">Where the object's box should be now, or an empty box when it is meant to be gone.</param>
    /// <returns>A cold signal giving the index of the object in the page's objects, or -1 when it is gone or the page could not be read.</returns>
    private IObservable<int> ReadAgain(PageObjectPick picked, PageRect expected)
    {
        var state = new RereadState();
        return LazySequence.Concat(Rereads(picked, expected, state))
            .TakeWhile(_ => !state.Finished)
            .Count()
            .Select(_ => Resolved(picked.Page, state));
    }

    /// <summary>Makes each attempt to read a page again, one at a time as the caller moves along.</summary>
    /// <param name="picked">The object that was edited.</param>
    /// <param name="expected">Where the object's box should be now, or an empty box when it is meant to be gone.</param>
    /// <param name="state">What the attempts found.</param>
    /// <returns>A cold signal per attempt.</returns>
    private IEnumerable<IObservable<RxVoid>> Rereads(PageObjectPick picked, PageRect expected, RereadState state)
    {
        for (var attempt = 0; attempt < ReadAttempts; attempt++)
        {
            yield return Reread(picked.Page).Select(_ => Attempted(picked, expected, state));
        }
    }

    /// <summary>Looks for the edited object in the page that was read again.</summary>
    /// <param name="picked">The object that was edited.</param>
    /// <param name="expected">Where the object's box should be now, or an empty box when it is meant to be gone.</param>
    /// <param name="state">What the attempts found.</param>
    /// <returns>The completion value.</returns>
    private RxVoid Attempted(PageObjectPick picked, PageRect expected, RereadState state)
    {
        if (!Pages.TryGetValue(picked.Page, out var objects))
        {
            return RxVoid.Default;
        }

        if (expected.Width <= 0)
        {
            // An object meant to be gone is not looked for.
            state.Gone = true;
            state.Finished = true;
            return RxVoid.Default;
        }

        state.Again = PageObjectHits.FindAgain(objects, picked.Object, expected);
        state.Finished = state.Again >= 0;
        return RxVoid.Default;
    }

    /// <summary>Says when the page could not be read again, and gives what the attempts found.</summary>
    /// <param name="page">The page.</param>
    /// <param name="state">What the attempts found.</param>
    /// <returns>The index of the object in the page's objects, or -1.</returns>
    private int Resolved(int page, RereadState state)
    {
        if (state.Gone)
        {
            return -1;
        }

        if (!Pages.ContainsKey(page))
        {
            // The failed read said why in Status; the edit's own "done" text would replace it, so it is shown as a notice too.
            Owner.SetNotice(LocalizedMessage.Literal(Status));
        }

        return state.Again;
    }

    /// <summary>Turns Edit mode off. The changes stay in the document; saving writes them as a PDF 2.0 file.</summary>
    private void LeaveEditing()
    {
        IsEditing = false;
        Status = UiText.Get("Edit mode is off.");
    }

    /// <summary>Forgets what was read and picked.</summary>
    private void Forget()
    {
        Pages.Clear();
        TextEdit = null;
        Selected = null;
        Group = [];
        Style = default;
        Hovered = null;
        MarksVersion++;
    }

    /// <summary>Adds a rectangle to the current page, in the middle of it.</summary>
    [ReactiveCommand]
    private void AddRectangle() => _ = this.AddObject(PageObjectDraftKind.Rectangle);

    /// <summary>Adds an ellipse to the current page, in the middle of it.</summary>
    [ReactiveCommand]
    private void AddEllipse() => _ = this.AddObject(PageObjectDraftKind.Ellipse);

    /// <summary>Adds a line to the current page, in the middle of it.</summary>
    [ReactiveCommand]
    private void AddLine() => _ = this.AddObject(PageObjectDraftKind.Line);

    /// <summary>Adds a line of text to the current page, in the middle of it.</summary>
    [ReactiveCommand]
    private void AddText() => _ = this.AddObject(PageObjectDraftKind.Text);

    /// <summary>Asks for a picture file and places it on the current page, in the middle of it.</summary>
    /// <returns>A signal that ends when the picture is placed or the choice was given up.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> AddPicture() =>
        !IsEditing || TextEdit is not null || Editor is not { } editor
            ? Signal.Return(RxVoid.Default)
            : Owner.Annotations.ChoosePictureInteraction.Handle(RxVoid.Default).ToSignal()
                .Where(static path => path is { Length: > 0 })
                .SwitchMap(path => this.PlacePicture(editor, Required.Value(path)));

    /// <summary>Copies the picked object to the clipboard, from a menu.</summary>
    [ReactiveCommand]
    private void CopyPickedObject() => _ = this.CopyPicked();

    /// <summary>Cuts the picked object to the clipboard, from a menu.</summary>
    [ReactiveCommand]
    private void CutPickedObject() => _ = this.CutPicked();

    /// <summary>Pastes the copied object on the page shown, from a menu.</summary>
    [ReactiveCommand]
    private void PasteObject() => _ = this.PasteCopied(Owner.CurrentPageIndex);

    /// <summary>Duplicates the picked object, from a menu.</summary>
    [ReactiveCommand]
    private void DuplicateObject() => _ = this.DuplicatePicked();

    /// <summary>Brings the picked object to the front, from a menu.</summary>
    [ReactiveCommand]
    private void BringToFront() => _ = this.BringPickedToFront();

    /// <summary>Brings the picked object forward one step, from a menu.</summary>
    [ReactiveCommand]
    private void BringForward() => _ = this.StepPicked(backward: false);

    /// <summary>Sends the picked object back one step, from a menu.</summary>
    [ReactiveCommand]
    private void SendBackward() => _ = this.StepPicked(backward: true);

    /// <summary>Sends the picked object to the back, from a menu.</summary>
    [ReactiveCommand]
    private void SendToBack() => _ = this.SendPickedToBack();

    /// <summary>Lines the picked objects up on their left edges.</summary>
    [ReactiveCommand]
    private void AlignLeft() => _ = this.AlignPicked(PageObjectAlignment.Left);

    /// <summary>Lines the picked objects up on their middles, left to right.</summary>
    [ReactiveCommand]
    private void AlignCentre() => _ = this.AlignPicked(PageObjectAlignment.Centre);

    /// <summary>Lines the picked objects up on their right edges.</summary>
    [ReactiveCommand]
    private void AlignRight() => _ = this.AlignPicked(PageObjectAlignment.Right);

    /// <summary>Lines the picked objects up on their top edges.</summary>
    [ReactiveCommand]
    private void AlignTop() => _ = this.AlignPicked(PageObjectAlignment.Top);

    /// <summary>Lines the picked objects up on their middles, top to bottom.</summary>
    [ReactiveCommand]
    private void AlignMiddle() => _ = this.AlignPicked(PageObjectAlignment.Middle);

    /// <summary>Lines the picked objects up on their bottom edges.</summary>
    [ReactiveCommand]
    private void AlignBottom() => _ = this.AlignPicked(PageObjectAlignment.Bottom);

    /// <summary>Spreads the picked objects evenly from left to right.</summary>
    [ReactiveCommand]
    private void SpreadAcross() => _ = this.SpreadPicked(across: true);

    /// <summary>Spreads the picked objects evenly from top to bottom.</summary>
    [ReactiveCommand]
    private void SpreadDown() => _ = this.SpreadPicked(across: false);

    /// <summary>Picks every object of the page shown.</summary>
    [ReactiveCommand]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void PickEveryObject() => Track(PickEveryObject(Owner.CurrentPageIndex));

    /// <summary>Writes the picked picture to a file, opens it in the program the system uses for it, and draws it again each time it is saved there.</summary>
    /// <returns>A signal that ends when the watching ends: after half an hour, when the tab closes, or when the picture cannot be changed.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> EditPickedPictureOutside()
    {
        if (!this.CanShape(out var picked) || picked.Object.Kind != PageObjectKind.Image || Editor is not { } editor)
        {
            Status = UiText.Get("Pick a picture to change in another program first.");
            return Signal.Return(RxVoid.Default);
        }

        return editor.ExtractPicture(picked.Page, picked.Object.Index)
            .TakeUntil(Lifetime)
            .SubscribeOn(TaskPoolSequencer.Default)
            .SwitchMap(static file => Signal.Start(() => OutsidePictureMixins.WriteOutsideCopy(file), TaskPoolSequencer.Default))
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .SwitchMap(path => this.OpenOutside(picked, path))
            .Catch<RxVoid, Exception>(this.SaveFailed);
    }

    /// <summary>Starts retyping the picked text's paragraph from a menu.</summary>
    [ReactiveCommand]
    private void EditPickedParagraph() => _ = this.BeginParagraphEdit();

    /// <summary>Asks for a web address or a page and makes the picked object a link to it.</summary>
    /// <returns>A signal that ends when the link is added or the question is given up.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> AddLinkToPicked()
    {
        if (!this.CanShape(out var picked))
        {
            Status = UiText.Get("Pick something first.");
            return Signal.Return(RxVoid.Default);
        }

        var asked = new TextPrompt(UiText.Get("Add a link"), UiText.Get("A web address such as https://example.com, or page: and a page number"), string.Empty, UiText.Get("Add the link"), false);
        return LinkPromptInteraction.Handle(asked).ToSignal()
            .Where(static target => target is { Length: > 0 })
            .Select(target => this.LinkChosen(picked, Required.Value(target)));
    }

    /// <summary>Asks for another picture file and draws it in place of the picked picture, in the same frame.</summary>
    /// <returns>A signal that ends when the picture is replaced or the choice is given up.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> ReplacePickedPicture()
    {
        if (!this.CanShape(out var picked) || picked.Object.Kind != PageObjectKind.Image)
        {
            Status = UiText.Get("Pick a picture first.");
            return Signal.Return(RxVoid.Default);
        }

        return Owner.Annotations.ChoosePictureInteraction.Handle(RxVoid.Default).ToSignal()
            .Where(static path => path is { Length: > 0 })
            .SwitchMap(path => this.ReplaceWith(picked, Required.Value(path)));
    }

    /// <summary>Crops the picked picture or drawing by a share of its size, from one side or from every side. What is cut off stays stored and is only hidden.</summary>
    /// <param name="how">The side and the percent, such as <c>left:10</c>; the side is left, top, right, bottom or all.</param>
    [ReactiveCommand]
    private void CropPickedPicture(string how)
    {
        if (!this.CanShape(out var picked) || picked.Object.Kind == PageObjectKind.Text || !PagePictureMixins.TryReadCrop(how, out var shares))
        {
            return;
        }

        var bounds = picked.Object.Bounds;
        var kept = new PageRect(
            bounds.Left + (bounds.Width * shares.Left),
            bounds.Top + (bounds.Height * shares.Top),
            bounds.Width * (1F - shares.Left - shares.Right),
            bounds.Height * (1F - shares.Top - shares.Bottom));
        var done = picked.Object.Kind == PageObjectKind.Image ? UiText.Get("Cropped the picture.") : UiText.Get("Cropped it.");
        Track(Edit(picked, _ => Required.Value(Editor).CropPicture(picked.Page, picked.Object.Index, shares), kept, done));
    }

    /// <summary>Asks where to save the picked picture and writes it there: as the JPEG the document holds, or as a PNG.</summary>
    /// <returns>A signal that ends when the picture is saved or the choice is given up.</returns>
    [ReactiveCommand]
    private IObservable<RxVoid> SavePickedPicture()
    {
        if (!this.CanShape(out var picked) || picked.Object.Kind != PageObjectKind.Image || Editor is not { } editor)
        {
            Status = UiText.Get("Pick a picture first.");
            return Signal.Return(RxVoid.Default);
        }

        return editor.ExtractPicture(picked.Page, picked.Object.Index)
            .TakeUntil(Lifetime)
            .SubscribeOn(TaskPoolSequencer.Default)
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .SwitchMap(file => Owner.PageTools.SaveImageInteraction.Handle(string.Create(CultureInfo.InvariantCulture, $"picture-{picked.Page + 1}.{file.Extension}")).ToSignal()
                .Where(static path => path is { Length: > 0 })
                .SwitchMap(path => this.WritePicture(Required.Value(path), file.Data)))
            .Catch<RxVoid, Exception>(this.SaveFailed);
    }

    /// <summary>Turns the picked object a quarter turn to the right.</summary>
    [ReactiveCommand]
    private void TurnRight() => _ = this.RotateSelected(QuarterTurn);

    /// <summary>Turns the picked object a quarter turn to the left.</summary>
    [ReactiveCommand]
    private void TurnLeft() => _ = this.RotateSelected(-QuarterTurn);

    /// <summary>Changes the fill colour of the picked object from a menu.</summary>
    /// <param name="rgb">The colour as six hexadecimal digits.</param>
    [ReactiveCommand]
    private void SetPickedFill(string rgb)
    {
        if (uint.TryParse(rgb, System.Globalization.NumberStyles.AllowHexSpecifier, System.Globalization.CultureInfo.InvariantCulture, out var colour))
        {
            _ = this.SetFill(colour);
        }
    }

    /// <summary>Changes the line colour of the picked object from a menu.</summary>
    /// <param name="rgb">The colour as six hexadecimal digits.</param>
    [ReactiveCommand]
    private void SetPickedLine(string rgb)
    {
        if (uint.TryParse(rgb, System.Globalization.NumberStyles.AllowHexSpecifier, System.Globalization.CultureInfo.InvariantCulture, out var colour))
        {
            _ = this.SetStroke(colour);
        }
    }

    /// <summary>Makes the picked objects more or less see-through from a menu.</summary>
    /// <param name="percent">How solid the objects are, as a whole number of percent.</param>
    [ReactiveCommand]
    private void SetPickedOpacity(string percent)
    {
        if (int.TryParse(percent, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var value) && value is >= 0 and <= WholePercent)
        {
            _ = this.Look(PageObjectLook.OfOpacity((float)value / WholePercent), UiText.Get("Changed how solid it is."));
        }
    }

    /// <summary>Changes how the colours of the picked objects mix with what is under them, from a menu.</summary>
    /// <param name="name">The blend mode's name, such as Multiply.</param>
    [ReactiveCommand]
    private void SetPickedBlend(string name)
    {
        if (Enum.TryParse<PageBlendMode>(name, false, out var blend) && Enum.IsDefined(blend))
        {
            _ = this.Look(PageObjectLook.OfBlend(blend), UiText.Get("Changed how its colours mix with the page."));
        }
    }

    /// <summary>Fills the picked objects with a gradient from a menu.</summary>
    /// <param name="how">The shape and colours as <c>linear:ANGLE:RRGGBB:RRGGBB</c> or <c>radial:RRGGBB:RRGGBB</c>.</param>
    [ReactiveCommand]
    private void SetPickedGradient(string how)
    {
        if (PageGradientText.TryParse(how, out var gradient))
        {
            _ = this.Look(PageObjectLook.OfGradient(gradient), UiText.Get("Filled it with a gradient."));
        }
    }

    /// <summary>Changes the dashes of the lines of the picked objects from a menu.</summary>
    /// <param name="name">The pattern: Solid, Dashed, Dotted or DashDot.</param>
    [ReactiveCommand]
    private void SetPickedDash(string name)
    {
        var dash = name switch
        {
            nameof(PageLineDash.Dashed) => PageLineDash.Dashed,
            nameof(PageLineDash.Dotted) => PageLineDash.Dotted,
            nameof(PageLineDash.DashDot) => PageLineDash.DashDot,
            _ => PageLineDash.Solid,
        };
        _lineDash = dash;
        _ = this.Look(PageObjectLook.OfLine(_lineDash, _lineCap, _lineJoin), UiText.Get("Changed the dashes."));
    }

    /// <summary>Changes the ends of the lines of the picked objects from a menu.</summary>
    /// <param name="name">The ends: Butt, Round or Square.</param>
    [ReactiveCommand]
    private void SetPickedCap(string name)
    {
        _lineCap = name switch
        {
            nameof(PageLineCap.Round) => PageLineCap.Round,
            nameof(PageLineCap.Square) => PageLineCap.Square,
            _ => PageLineCap.Butt,
        };
        _ = this.Look(PageObjectLook.OfLine(_lineDash, _lineCap, _lineJoin), UiText.Get("Changed the line ends."));
    }

    /// <summary>Changes the corners of the lines of the picked objects from a menu.</summary>
    /// <param name="name">The corners: Miter, Round or Bevel.</param>
    [ReactiveCommand]
    private void SetPickedJoin(string name)
    {
        _lineJoin = name switch
        {
            nameof(PageLineJoin.Round) => PageLineJoin.Round,
            nameof(PageLineJoin.Bevel) => PageLineJoin.Bevel,
            _ => PageLineJoin.Miter,
        };
        _ = this.Look(PageObjectLook.OfLine(_lineDash, _lineCap, _lineJoin), UiText.Get("Changed the line corners."));
    }

    /// <summary>Makes the picked object a tenth larger, keeping its top left corner where it is. For text this is a larger size.</summary>
    [ReactiveCommand]
    private void GrowPicked() => _ = this.ScaleSelected(GrowFactor);

    /// <summary>Makes the picked object a tenth smaller, keeping its top left corner where it is. For text this is a smaller size.</summary>
    [ReactiveCommand]
    private void ShrinkPicked() => _ = this.ScaleSelected(1F / GrowFactor);

    /// <summary>Flips the picked object from left to right about the middle of its box.</summary>
    [ReactiveCommand]
    private void FlipAcross() => _ = this.FlipSelected(across: true);

    /// <summary>Flips the picked object from top to bottom about the middle of its box.</summary>
    [ReactiveCommand]
    private void FlipDown() => _ = this.FlipSelected(across: false);

    /// <summary>Chooses the family of font for new text and for restyled text, from a menu.</summary>
    /// <param name="family">The name of a <see cref="PageTextFamily"/>.</param>
    [ReactiveCommand]
    private void ChooseTextFamily(string family)
    {
        if (Enum.TryParse<PageTextFamily>(family, out var chosen))
        {
            NewTextFamily = chosen;
        }
    }

    /// <summary>Makes new text and restyled text bold, or not, from a menu.</summary>
    [ReactiveCommand]
    private void ToggleTextBold() => NewTextBold = !NewTextBold;

    /// <summary>Makes new text and restyled text italic, or not, from a menu.</summary>
    [ReactiveCommand]
    private void ToggleTextItalic() => NewTextItalic = !NewTextItalic;

    /// <summary>Sets the picked text in the font chosen for text, from a menu.</summary>
    [ReactiveCommand]
    private void ApplyTextFont() => _ = this.RestyleSelectedText();

    /// <summary>Sets the picked text to a size, from a menu.</summary>
    /// <param name="points">The size in points as digits.</param>
    [ReactiveCommand]
    private void SetPickedTextSize(string points)
    {
        if (float.TryParse(points, NumberStyles.Float, CultureInfo.InvariantCulture, out var size) && size > 0)
        {
            _ = this.RestyleSelectedText(size);
        }
    }
}
