// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.CompilerServices;
using HyperPdf.Core;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPresentation.Controls.Sheets;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Resizes, turns and paints the picked objects.</summary>
internal static class PageObjectShapeMixins
{
    /// <summary>What is said once an object is resized.</summary>
    private const string ResizedText = "Resized.";

    /// <summary>The least side an object can be dragged to, in page units, so it is never lost.</summary>
    private const double LeastSide = 2;

    /// <summary>Half of a length.</summary>
    private const float HalfOf = 0.5F;

    /// <summary>The degrees in a half turn, for turning degrees into radians.</summary>
    private const float HalfTurn = 180F;

    /// <summary>Gets the middle of a box.</summary>
    /// <param name="bounds">The box.</param>
    /// <returns>The middle in page space.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector2 MiddleOf(PageRect bounds) => new(bounds.Left + (bounds.Width * HalfOf), bounds.Top + (bounds.Height * HalfOf));

    /// <summary>Resizes, turns and paints the picked objects.</summary>
    /// <param name="editing">The editing of the page's own text, pictures and shapes.</param>
    extension(PageContentEditViewModel editing)
    {
        /// <summary>Starts resizing the picked object from a handle.</summary>
        /// <param name="page">The page pressed.</param>
        /// <param name="point">The press in page space.</param>
        /// <param name="reach">How far from a handle's centre still counts as on it, in points.</param>
        /// <returns><see langword="true"/> when a handle was under the point and a resize began.</returns>
        internal bool BeginResize(int page, PagePoint point, float reach)
        {
            if (!editing.IsEditing || editing.TextEdit is not null || editing.Selected is not { } picked || picked.Page != page)
            {
                return false;
            }

            // Several picked objects have one box around them, and its handles resize them all together.
            var box = editing.Group.Length > 0 ? editing.GroupBounds() : picked.Object.Bounds;
            var grip = SheetGrips.At(new(box.Left, box.Top, box.Width, box.Height), point.X, point.Y, reach);
            if (grip == SheetGrip.None)
            {
                return false;
            }

            editing.ResizeGrip = grip;
            editing.ResizeFrom = box;
            editing.ResizeBounds = editing.ResizeFrom;
            editing.MarksVersion++;
            return true;
        }

        /// <summary>Moves the outline of the object being resized with the pointer.</summary>
        /// <param name="point">The pointer in page space.</param>
        /// <param name="keepShape">Whether the box keeps its proportions.</param>
        internal void ResizeTo(PagePoint point, bool keepShape)
        {
            if (!editing.IsResizing)
            {
                return;
            }

            var from = editing.ResizeFrom;
            var to = SheetGrips.Drag(new(from.Left, from.Top, from.Width, from.Height), editing.ResizeGrip, point.X, point.Y, LeastSide, keepShape);
            editing.ResizeBounds = new((float)to.X, (float)to.Y, (float)to.Width, (float)to.Height);
            editing.MarksVersion++;
        }

        /// <summary>Ends a resize and writes the new size to the page.</summary>
        /// <returns><see langword="true"/> when a resize was going.</returns>
        internal bool EndResize()
        {
            if (!editing.IsResizing)
            {
                return false;
            }

            var from = editing.ResizeFrom;
            var to = editing.ResizeBounds;
            editing.ResizeGrip = SheetGrip.None;
            editing.ResizeBounds = default;
            editing.MarksVersion++;
            if (to != from && editing.CanGroup(out var group))
            {
                editing.ShapePicks(group, PageObjectBoxes.Fit(from, to), UiText.Get(ResizedText));
            }
            else if (to != from && editing.Selected is { } picked)
            {
                var change = PageObjectBoxes.Fit(from, to);
                editing.Track(editing.Edit(picked, _ => Required.Value(editing.Editor).Transform(picked.Page, picked.Object.Index, change), to, UiText.Get(ResizedText)));
            }

            return true;
        }

        /// <summary>Turns the picked object about the middle of its box.</summary>
        /// <param name="degrees">How far to turn, clockwise as seen on the page.</param>
        /// <returns><see langword="true"/> when an object is picked, so the key that asked is used.</returns>
        internal bool RotateSelected(float degrees)
        {
            if (editing.CanGroup(out var group))
            {
                editing.ShapePicks(group, Matrix3x2.CreateRotation(degrees * MathF.PI / HalfTurn, MiddleOf(PageObjectLayout.Union(PageObjectGroupMixins.BoxesOf(group)))), UiText.Get("Turned."));
                return true;
            }

            if (!editing.CanShape(out var picked))
            {
                return false;
            }

            var middle = MiddleOf(picked.Object.Bounds);
            var change = Matrix3x2.CreateRotation(degrees * MathF.PI / HalfTurn, middle);
            editing.Shape(picked, change, UiText.Get("Turned."));
            return true;
        }

        /// <summary>Flips the picked object.</summary>
        /// <param name="across">True to flip from left to right, false to flip from top to bottom.</param>
        /// <returns><see langword="true"/> when an object is picked.</returns>
        internal bool FlipSelected(bool across)
        {
            if (editing.CanGroup(out var group))
            {
                editing.ShapePicks(group, Matrix3x2.CreateScale(across ? -1F : 1F, across ? 1F : -1F, MiddleOf(PageObjectLayout.Union(PageObjectGroupMixins.BoxesOf(group)))), UiText.Get("Flipped."));
                return true;
            }

            if (!editing.CanShape(out var picked))
            {
                return false;
            }

            var middle = MiddleOf(picked.Object.Bounds);
            var change = Matrix3x2.CreateScale(across ? -1F : 1F, across ? 1F : -1F, middle);
            editing.Shape(picked, change, UiText.Get("Flipped."));
            return true;
        }

        /// <summary>Scales the picked object, keeping its top left corner where it is.</summary>
        /// <param name="factor">The scale, 1 for none.</param>
        /// <returns><see langword="true"/> when an object is picked.</returns>
        internal bool ScaleSelected(float factor)
        {
            if (editing.CanGroup(out var group))
            {
                var around = PageObjectLayout.Union(PageObjectGroupMixins.BoxesOf(group));
                editing.ShapePicks(group, Matrix3x2.CreateScale(factor, factor, new(around.Left, around.Top)), UiText.Get(ResizedText));
                return true;
            }

            if (!editing.CanShape(out var picked))
            {
                return false;
            }

            var bounds = picked.Object.Bounds;
            var change = Matrix3x2.CreateScale(factor, factor, new(bounds.Left, bounds.Top));
            editing.Shape(picked, change, UiText.Get(ResizedText));
            return true;
        }

        /// <summary>Changes the fill colour of the picked object.</summary>
        /// <param name="rgb">The colour as 0xRRGGBB.</param>
        /// <returns><see langword="true"/> when an object is picked.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal bool SetFill(uint rgb) => editing.Paint(new(true, rgb, false, 0), UiText.Get("Changed the fill colour."));

        /// <summary>Changes the stroke colour of the picked object.</summary>
        /// <param name="rgb">The colour as 0xRRGGBB.</param>
        /// <returns><see langword="true"/> when an object is picked.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal bool SetStroke(uint rgb) => editing.Paint(new(false, 0, true, rgb), UiText.Get("Changed the line colour."));

        /// <summary>Changes how the picked objects are drawn besides their colours.</summary>
        /// <param name="look">What to change.</param>
        /// <param name="done">What to say once it is made.</param>
        /// <returns><see langword="true"/> when an object is picked.</returns>
        internal bool Look(PageObjectLook look, string done)
        {
            if (editing.CanGroup(out var group))
            {
                editing.LookPicks(group, look, done);
                return true;
            }

            if (!editing.CanShape(out var picked))
            {
                return false;
            }

            editing.Track(editing.Edit(picked, _ => Required.Value(editing.Editor).SetLookMany(picked.Page, [picked.Object.Index], look), picked.Object.Bounds, done));
            return true;
        }

        /// <summary>Reads how the picked object is painted, so the properties bar shows it.</summary>
        /// <returns>A cold signal that ends when the style is read.</returns>
        internal IObservable<RxVoid> LoadStyle()
        {
            if (editing.Selected is not { } picked || editing.Editor is not { } editor)
            {
                editing.Style = default;
                return Signal.Return(RxVoid.Default);
            }

            return editor.ReadStyle(picked.Page, picked.Object.Index)
                .TakeUntil(editing.Lifetime)
                .SubscribeOn(TaskPoolSequencer.Default)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Select(style => editing.StyleRead(picked, style))
                .Catch<RxVoid, Exception>(editing.StyleFailed);
        }

        /// <summary>Tells whether an object is picked and Edit mode lets it be reshaped.</summary>
        /// <param name="picked">Receives the picked object.</param>
        /// <returns><see langword="true"/> when it can be reshaped.</returns>
        internal bool CanShape([NotNullWhen(true)] out PageObjectPick? picked)
        {
            picked = editing.Selected;
            return editing.IsEditing && editing.TextEdit is null && picked is not null && editing.Group.Length == 0;
        }

        /// <summary>Shows the style that was read, unless the pick moved on meanwhile.</summary>
        /// <param name="picked">The object the style was read for.</param>
        /// <param name="style">How the object is painted.</param>
        /// <returns>The completion value.</returns>
        private RxVoid StyleRead(PageObjectPick picked, PageObjectStyle style)
        {
            if (editing.Selected is { } now && now.Page == picked.Page && now.Object.Index == picked.Object.Index)
            {
                editing.Style = style;
                editing.MarksVersion++;
            }

            return RxVoid.Default;
        }

        /// <summary>Clears the style when it could not be read, or passes on a failure that is not expected.</summary>
        /// <param name="error">The failure.</param>
        /// <returns>A signal that ends for an expected failure, or fails with the same error.</returns>
        private IObservable<RxVoid> StyleFailed(Exception error)
        {
            if (error is OperationCanceledException && editing.Lifetime.IsCancellationRequested)
            {
                return Signal.Return(RxVoid.Default);
            }

            if (error is not (InvalidDataException or IOException or InvalidOperationException or ArgumentOutOfRangeException))
            {
                return Signal.Throw<RxVoid>(error);
            }

            editing.Style = default;
            return Signal.Return(RxVoid.Default);
        }

        /// <summary>Writes a change of shape to the page.</summary>
        /// <param name="picked">The object.</param>
        /// <param name="change">The change in page space.</param>
        /// <param name="done">What to say once it is made.</param>
        private void Shape(PageObjectPick picked, Matrix3x2 change, string done)
        {
            var expected = PageObjectBoxes.Carry(picked.Object.Bounds, change);
            editing.Track(editing.Edit(picked, _ => Required.Value(editing.Editor).Transform(picked.Page, picked.Object.Index, change), expected, done));
        }

        /// <summary>Writes a change of colour to the page.</summary>
        /// <param name="colors">What to change.</param>
        /// <param name="done">What to say once it is made.</param>
        /// <returns><see langword="true"/> when an object is picked.</returns>
        private bool Paint(PageObjectColors colors, string done)
        {
            if (editing.CanGroup(out var group))
            {
                editing.PaintPicks(group, colors, done);
                return true;
            }

            if (!editing.CanShape(out var picked))
            {
                return false;
            }

            editing.Track(editing.Edit(picked, _ => Required.Value(editing.Editor).SetColors(picked.Page, picked.Object.Index, colors), picked.Object.Bounds, done));
            return true;
        }
    }
}
