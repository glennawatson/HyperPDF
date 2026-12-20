// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core;
using HyperPdf.Core.Geometry;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Copies, pastes and orders the picked objects.</summary>
internal static class PageObjectCopyMixins
{
    /// <summary>How far down and right a copy placed on its own page lies from the original, in points, so it can be seen and picked.</summary>
    private const float CopyStep = 12F;

    /// <summary>Copies, pastes and orders the picked objects.</summary>
    /// <param name="editing">The editing of the page's own text, pictures and shapes.</param>
    extension(PageContentEditViewModel editing)
    {
        /// <summary>Remembers the picked object, to paste it later.</summary>
        /// <returns><see langword="true"/> when one object is picked.</returns>
        internal bool CopyPicked()
        {
            if (!editing.CanShape(out var picked))
            {
                return false;
            }

            editing.Clipboard = picked;
            editing.Status = UiText.Get("Copied.");
            return true;
        }

        /// <summary>Remembers the picked object and removes it from the page.</summary>
        /// <returns><see langword="true"/> when one object is picked.</returns>
        internal bool CutPicked() => editing.CopyPicked() && editing.DeleteSelected();

        /// <summary>Paints another copy of the picked object, a little down and right of it.</summary>
        /// <returns><see langword="true"/> when one object is picked.</returns>
        internal bool DuplicatePicked()
        {
            if (!editing.CanShape(out var picked))
            {
                return false;
            }

            editing.Track(editing.CopyOnto(picked, picked.Page, new(CopyStep, CopyStep), UiText.Get("Duplicated.")));
            return true;
        }

        /// <summary>Paints the copied object on a page, where it was on its page; on the page it came from it is put a little down and right.</summary>
        /// <param name="page">The page to paste on.</param>
        /// <returns><see langword="true"/> when something was copied.</returns>
        internal bool PasteCopied(int page)
        {
            if (!editing.IsEditing || editing.TextEdit is not null || editing.Clipboard is not { } copied || page < 0)
            {
                return false;
            }

            var offset = page == copied.Page ? new PagePoint(CopyStep, CopyStep) : default;
            editing.Track(editing.CopyOnto(copied, page, offset, UiText.Get("Pasted.")));
            return true;
        }

        /// <summary>Moves the picked object in front of everything else on its page.</summary>
        /// <returns><see langword="true"/> when one object is picked.</returns>
        internal bool BringPickedToFront()
        {
            if (!editing.CanShape(out var picked))
            {
                return false;
            }

            // The object is written again at the end of the page, so it is found again by what it is and where it is.
            editing.Track(editing.Edit(picked, _ => Required.Value(editing.Editor).BringToFront(picked.Page, picked.Object.Index), picked.Object.Bounds, UiText.Get("Brought to the front.")));
            return true;
        }

        /// <summary>Moves the picked object one step forward or back.</summary>
        /// <param name="backward">True to move it one step back, false to move it one step forward.</param>
        /// <returns><see langword="true"/> when one object is picked.</returns>
        internal bool StepPicked(bool backward)
        {
            if (!editing.CanShape(out var picked))
            {
                return false;
            }

            // The object is written again at the end of the page, so it is found again by what it is and where it is.
            if (backward)
            {
                editing.Track(editing.Edit(picked, _ => Required.Value(editing.Editor).SendBackward(picked.Page, picked.Object.Index), picked.Object.Bounds, UiText.Get("Sent back one step.")));
            }
            else
            {
                editing.Track(editing.Edit(picked, _ => Required.Value(editing.Editor).BringForward(picked.Page, picked.Object.Index), picked.Object.Bounds, UiText.Get("Brought forward one step.")));
            }

            return true;
        }

        /// <summary>Moves the picked object behind everything else on its page.</summary>
        /// <returns><see langword="true"/> when one object is picked.</returns>
        internal bool SendPickedToBack()
        {
            if (!editing.CanShape(out var picked))
            {
                return false;
            }

            editing.Track(editing.Edit(picked, _ => Required.Value(editing.Editor).SendToBack(picked.Page, picked.Object.Index), picked.Object.Bounds, UiText.Get("Sent to the back.")));
            return true;
        }

        /// <summary>Finds an object again on its page. It may have moved or the page may have been edited since it was picked or copied.</summary>
        /// <param name="source">The object as it was.</param>
        /// <returns>A cold signal giving the object's number now, or -1 when it is gone.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private IObservable<int> FindSource(PageObjectPick source) =>
            editing.Reread(source.Page).Select(_ => editing.SourceIndex(source));

        /// <summary>Gets the number an object has on its page as it was read again.</summary>
        /// <param name="source">The object as it was.</param>
        /// <returns>The object's number now, or -1 when it is gone.</returns>
        private int SourceIndex(PageObjectPick source)
        {
            if (!editing.Pages.TryGetValue(source.Page, out var objects))
            {
                return -1;
            }

            var at = PageObjectHits.FindAgain(objects, source.Object, source.Object.Bounds);
            return at < 0 ? -1 : objects[at].Index;
        }

        /// <summary>Paints a copy of an object on a page, then reads the page again and picks the newest object, which is the copy.</summary>
        /// <param name="source">The object to copy, as it was when it was picked or copied.</param>
        /// <param name="page">The page the copy goes on.</param>
        /// <param name="offset">How far from the original's place the copy goes, in page space.</param>
        /// <param name="done">What to say once the copy is made.</param>
        /// <returns>A cold signal that ends when the page is read again.</returns>
        private IObservable<RxVoid> CopyOnto(PageObjectPick source, int page, PagePoint offset, string done) =>
            editing.Editor is not { } editor
                ? Signal.Return(RxVoid.Default)
                : editing.FindSource(source)
                    .SwitchMap(index => index < 0
                        ? Signal.Return(RxVoid.Default)
                        : editing.Call(editor.Copy(source.Page, index, page, offset))
                            .SwitchMap(_ => editing.Reread(page))
                            .Select(_ => editing.Pasted(page, done)))
                    .Catch<RxVoid, Exception>(editing.EditFailed);

        /// <summary>Picks the newest object of a page, which is the copy just painted, and says what was done.</summary>
        /// <param name="page">The page the copy went on.</param>
        /// <param name="done">What to say.</param>
        /// <returns>The completion value.</returns>
        private RxVoid Pasted(int page, string done)
        {
            editing.Select(editing.Pages.TryGetValue(page, out var now) && now.Length > 0 ? new PageObjectPick(page, now[^1]) : null);
            editing.Hovered = null;
            editing.Owner.ReportPageChange(page);
            editing.Status = done;
            return RxVoid.Default;
        }
    }
}
