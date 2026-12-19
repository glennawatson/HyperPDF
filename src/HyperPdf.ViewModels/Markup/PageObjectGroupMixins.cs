// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Numerics;
using HyperPdf.Core;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Picks, lines up and changes several objects together.</summary>
internal static class PageObjectGroupMixins
{
    /// <summary>The fewest objects that can be spread evenly.</summary>
    private const int SpreadMinimum = 3;

    /// <summary>Makes a copy of the picks without one.</summary>
    /// <param name="picks">The picks.</param>
    /// <param name="at">The place of the pick to leave out.</param>
    /// <returns>The remaining picks.</returns>
    internal static PageObjectPick[] Remove(PageObjectPick[] picks, int at)
    {
        var rest = new PageObjectPick[picks.Length - 1];
        Array.Copy(picks, 0, rest, 0, at);
        Array.Copy(picks, at + 1, rest, at, picks.Length - at - 1);
        return rest;
    }

    /// <summary>Gets the boxes of picks.</summary>
    /// <param name="picks">The picks.</param>
    /// <returns>Their boxes, in the same order.</returns>
    internal static PageRect[] BoxesOf(PageObjectPick[] picks)
    {
        var boxes = new PageRect[picks.Length];
        for (var i = 0; i < picks.Length; i++)
        {
            boxes[i] = picks[i].Object.Bounds;
        }

        return boxes;
    }

    /// <summary>Tells whether two picks are the same object on the same page.</summary>
    /// <param name="first">The first pick.</param>
    /// <param name="second">The second pick.</param>
    /// <returns><see langword="true"/> when both name the same object.</returns>
    private static bool IsSame(PageObjectPick first, PageObjectPick second) => first.Page == second.Page && first.Object.Index == second.Object.Index;

    /// <summary>Finds a pick among others.</summary>
    /// <param name="picks">The picks.</param>
    /// <param name="hit">The pick to find.</param>
    /// <returns>Its place, or -1.</returns>
    private static int IndexOf(PageObjectPick[] picks, PageObjectPick hit)
    {
        for (var i = 0; i < picks.Length; i++)
        {
            if (IsSame(picks[i], hit))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Picks, lines up and changes several objects together.</summary>
    /// <param name="editing">The editing of the page's own text, pictures and shapes.</param>
    extension(PageContentEditViewModel editing)
    {
        /// <summary>Picks an object or takes it out of the pick, as a press with Shift or Control does.</summary>
        /// <param name="page">The page pressed.</param>
        /// <param name="point">The point pressed in page space.</param>
        /// <returns>A cold signal that ends once the page has been read and the pick changed.</returns>
        internal IObservable<RxVoid> ExtendPick(int page, PagePoint point)
        {
            if (!editing.IsEditing || page < 0)
            {
                return Signal.Return(RxVoid.Default);
            }

            editing.CommitText();
            return editing.Load(page).Select(_ => editing.Extended(page, point));
        }

        /// <summary>Gets the box around every picked object.</summary>
        /// <returns>The box in page space, or an empty box when nothing is picked.</returns>
        internal PageRect GroupBounds()
        {
            if (editing.Selected is not { } primary)
            {
                return default;
            }

            var boxes = new PageRect[editing.Group.Length + 1];
            boxes[0] = primary.Object.Bounds;
            for (var i = 0; i < editing.Group.Length; i++)
            {
                boxes[i + 1] = editing.Group[i].Object.Bounds;
            }

            return PageObjectLayout.Union(boxes);
        }

        /// <summary>Tells whether a point is on any of the picked objects.</summary>
        /// <param name="page">The page.</param>
        /// <param name="point">The point in page space.</param>
        /// <returns><see langword="true"/> when a picked object is under the point.</returns>
        internal bool IsOverPicked(int page, PagePoint point)
        {
            if (editing.Selected is not { } primary || primary.Page != page)
            {
                return false;
            }

            if (primary.Object.Bounds.Contains(point))
            {
                return true;
            }

            for (var i = 0; i < editing.Group.Length; i++)
            {
                if (editing.Group[i].Object.Bounds.Contains(point))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Lines the picked objects up.</summary>
        /// <param name="alignment">The edge or middle to line up on.</param>
        /// <returns><see langword="true"/> when more than one object is picked, so the change was asked for.</returns>
        internal bool AlignPicked(PageObjectAlignment alignment)
        {
            if (!editing.CanGroup(out var picks))
            {
                return false;
            }

            var boxes = BoxesOf(picks);
            var moves = new PagePoint[picks.Length];
            PageObjectLayout.Align(boxes, alignment, moves);
            editing.MovePicks(picks, boxes, moves, UiText.Get("Lined up."));
            return true;
        }

        /// <summary>Spreads the picked objects so the gaps between them are equal.</summary>
        /// <param name="across">True to spread from left to right, false to spread from top to bottom.</param>
        /// <returns><see langword="true"/> when at least three objects are picked.</returns>
        internal bool SpreadPicked(bool across)
        {
            if (!editing.CanGroup(out var picks) || picks.Length < SpreadMinimum)
            {
                return false;
            }

            var boxes = BoxesOf(picks);
            var moves = new PagePoint[picks.Length];
            PageObjectLayout.Spread(boxes, across, moves);
            editing.MovePicks(picks, boxes, moves, UiText.Get("Spread evenly."));
            return true;
        }

        /// <summary>Picks every object of a page that was read.</summary>
        /// <param name="page">The page.</param>
        /// <returns>The completion value.</returns>
        internal RxVoid PickedEvery(int page)
        {
            if (!editing.Pages.TryGetValue(page, out var objects) || objects.Length == 0)
            {
                return RxVoid.Default;
            }

            var all = new PageObjectPick[objects.Length];
            for (var i = 0; i < objects.Length; i++)
            {
                all[i] = new(page, objects[i]);
            }

            editing.Selected = all[0];
            editing.Group = all.Length > 1 ? all[1..] : [];
            editing.Track(editing.LoadStyle());
            editing.Status = UiText.Format("Picked {0} objects.", editing.PickedCount);
            editing.MarksVersion++;
            return RxVoid.Default;
        }

        /// <summary>Moves several picked objects by the same distance, as one step.</summary>
        /// <param name="deltaX">How far to move right, in page space points.</param>
        /// <param name="deltaY">How far to move down, in page space points.</param>
        /// <returns><see langword="true"/> when several objects are picked.</returns>
        internal bool MoveGroup(float deltaX, float deltaY)
        {
            if (!editing.CanGroup(out var picks))
            {
                return false;
            }

            var boxes = BoxesOf(picks);
            var moves = new PagePoint[picks.Length];
            for (var i = 0; i < moves.Length; i++)
            {
                moves[i] = new(deltaX, deltaY);
            }

            editing.MovePicks(picks, boxes, moves, UiText.Get("Moved."));
            return true;
        }

        /// <summary>Removes several picked objects as one step.</summary>
        /// <returns><see langword="true"/> when several objects are picked.</returns>
        internal bool DeleteGroup()
        {
            if (!editing.CanGroup(out var picks))
            {
                return false;
            }

            var indexes = new int[picks.Length];
            for (var i = 0; i < picks.Length; i++)
            {
                indexes[i] = picks[i].Object.Index;
            }

            var gone = new PageRect[picks.Length];
            editing.Track(editing.EditGroup(picks, gone, () => Required.Value(editing.Editor).DeleteMany(picks[0].Page, indexes), UiText.Get("Removed.")));
            return true;
        }

        /// <summary>Tells whether several objects are picked and Edit mode lets them be changed.</summary>
        /// <param name="picks">Receives the picked objects, the main pick first.</param>
        /// <returns><see langword="true"/> when more than one object is picked.</returns>
        internal bool CanGroup(out PageObjectPick[] picks)
        {
            if (!editing.IsEditing || editing.TextEdit is not null || editing.Selected is not { } primary || editing.Group.Length == 0)
            {
                picks = [];
                return false;
            }

            picks = [primary, .. editing.Group];
            return true;
        }

        /// <summary>Writes the same change of shape to each picked object.</summary>
        /// <param name="picks">The objects.</param>
        /// <param name="change">The change in page space, the same for every object so the group keeps its arrangement.</param>
        /// <param name="done">What to say once it is made.</param>
        internal void ShapePicks(PageObjectPick[] picks, Matrix3x2 change, string done)
        {
            var changes = new PageObjectChange[picks.Length];
            var expected = new PageRect[picks.Length];
            for (var i = 0; i < picks.Length; i++)
            {
                changes[i] = new(picks[i].Object.Index, change);
                expected[i] = PageObjectHandles.Carry(picks[i].Object.Bounds, change);
            }

            editing.Track(editing.EditGroup(picks, expected, () => Required.Value(editing.Editor).TransformMany(picks[0].Page, changes), done));
        }

        /// <summary>Writes a change of colour to each picked object.</summary>
        /// <param name="picks">The objects.</param>
        /// <param name="colors">What to change.</param>
        /// <param name="done">What to say once it is made.</param>
        internal void PaintPicks(PageObjectPick[] picks, PageObjectColors colors, string done)
        {
            var indexes = new int[picks.Length];
            var expected = BoxesOf(picks);
            for (var i = 0; i < picks.Length; i++)
            {
                indexes[i] = picks[i].Object.Index;
            }

            editing.Track(editing.EditGroup(picks, expected, () => Required.Value(editing.Editor).SetColorsMany(picks[0].Page, indexes, colors), done));
        }

        /// <summary>Writes a change of how objects are drawn to each picked object.</summary>
        /// <param name="picks">The objects.</param>
        /// <param name="look">What to change.</param>
        /// <param name="done">What to say once it is made.</param>
        internal void LookPicks(PageObjectPick[] picks, PageObjectLook look, string done)
        {
            var indexes = new int[picks.Length];
            var expected = BoxesOf(picks);
            for (var i = 0; i < picks.Length; i++)
            {
                indexes[i] = picks[i].Object.Index;
            }

            editing.Track(editing.EditGroup(picks, expected, () => Required.Value(editing.Editor).SetLookMany(picks[0].Page, indexes, look), done));
        }

        /// <summary>Adds the object under a point to the pick, or takes it out, once its page is read.</summary>
        /// <param name="page">The page pressed.</param>
        /// <param name="point">The point pressed in page space.</param>
        /// <returns>The completion value.</returns>
        private RxVoid Extended(int page, PagePoint point)
        {
            if (editing.Selected is not { } primary || primary.Page != page || editing.Pick(page, point) is not { } hit)
            {
                return RxVoid.Default;
            }

            editing.Toggle(primary, hit);
            editing.Track(editing.LoadStyle());
            editing.Status = UiText.Format("Picked {0} objects.", editing.PickedCount);
            editing.MarksVersion++;
            return RxVoid.Default;
        }

        /// <summary>Adds an object to the pick, or takes it out when it is picked already.</summary>
        /// <param name="primary">The main pick.</param>
        /// <param name="hit">The object pressed.</param>
        private void Toggle(PageObjectPick primary, PageObjectPick hit)
        {
            if (IsSame(hit, primary))
            {
                // Taking away the main pick hands it to the next one.
                editing.Selected = editing.Group.Length > 0 ? editing.Group[0] : null;
                editing.Group = editing.Group.Length > 1 ? editing.Group[1..] : [];
                return;
            }

            var at = IndexOf(editing.Group, hit);
            editing.Group = at >= 0 ? Remove(editing.Group, at) : [.. editing.Group, hit];
        }

        /// <summary>Writes a move of each picked object to the page.</summary>
        /// <param name="picks">The objects.</param>
        /// <param name="boxes">Their boxes now.</param>
        /// <param name="moves">How far each moves.</param>
        /// <param name="done">What to say once it is made.</param>
        private void MovePicks(PageObjectPick[] picks, PageRect[] boxes, PagePoint[] moves, string done)
        {
            var changes = new PageObjectChange[picks.Length];
            var expected = new PageRect[picks.Length];
            for (var i = 0; i < picks.Length; i++)
            {
                changes[i] = new(picks[i].Object.Index, Matrix3x2.CreateTranslation(moves[i].X, moves[i].Y));
                expected[i] = boxes[i] with { Left = boxes[i].Left + moves[i].X, Top = boxes[i].Top + moves[i].Y };
            }

            editing.Track(editing.EditGroup(picks, expected, () => Required.Value(editing.Editor).TransformMany(picks[0].Page, changes), done));
        }

        /// <summary>Finds objects again after an edit.</summary>
        /// <param name="page">The page.</param>
        /// <param name="picks">The objects that were changed.</param>
        /// <param name="expected">Where each object's box should be now, or an empty box for an object that is meant to be gone.</param>
        /// <returns>The objects found, in the order of <paramref name="picks"/>.</returns>
        private List<PageObjectPick> FindAgainAll(int page, PageObjectPick[] picks, PageRect[] expected)
        {
            var found = new List<PageObjectPick>(picks.Length);
            if (!editing.Pages.TryGetValue(page, out var objects))
            {
                return found;
            }

            for (var i = 0; i < picks.Length; i++)
            {
                var at = expected[i].Width > 0 ? PageObjectHits.FindAgain(objects, picks[i].Object, expected[i]) : -1;
                if (at >= 0)
                {
                    found.Add(new(page, objects[at]));
                }
            }

            return found;
        }

        /// <summary>Runs one edit of several objects, then reads the page again and picks them where they should now be.</summary>
        /// <param name="picks">The objects being changed.</param>
        /// <param name="expected">Where each object's box should be afterwards, or an empty box for an object that is meant to be gone.</param>
        /// <param name="edit">The change.</param>
        /// <param name="done">What to say once the edit is made.</param>
        /// <returns>A cold signal that ends when the page is read again.</returns>
        private IObservable<RxVoid> EditGroup(PageObjectPick[] picks, PageRect[] expected, Func<IObservable<RxVoid>> edit, string done) =>
            editing.Editor is null
                ? Signal.Return(RxVoid.Default)
                : editing.Call(edit())
                    .SwitchMap(_ => editing.Reread(picks[0].Page))
                    .Select(_ => editing.GroupEdited(picks, expected, done))
                    .Catch<RxVoid, Exception>(editing.EditFailed);

        /// <summary>Picks the edited objects where they should now be and says what was done.</summary>
        /// <param name="picks">The objects that were changed.</param>
        /// <param name="expected">Where each object's box should be now, or an empty box for an object that is meant to be gone.</param>
        /// <param name="done">What to say.</param>
        /// <returns>The completion value.</returns>
        private RxVoid GroupEdited(PageObjectPick[] picks, PageRect[] expected, string done)
        {
            var page = picks[0].Page;
            var found = editing.FindAgainAll(page, picks, expected);
            editing.Selected = found.Count > 0 ? found[0] : null;
            editing.Group = found.Count > 1 ? found.GetRange(1, found.Count - 1).ToArray() : [];
            editing.Track(editing.LoadStyle());
            editing.Hovered = null;
            editing.Owner.ReportPageChange(page);
            editing.Status = done;
            editing.MarksVersion++;
            return RxVoid.Default;
        }
    }
}
