// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Adds text, shapes and pictures to the page.</summary>
internal static class PageObjectAddMixins
{
    /// <summary>How much of the page's width a new shape takes.</summary>
    private const float NewShapeShare = 0.3F;

    /// <summary>The height of a new shape as a share of its width.</summary>
    private const float NewShapeHeight = 0.6F;

    /// <summary>The size of the text of a new line of words, in points.</summary>
    private const float NewTextSize = 18F;

    /// <summary>The width a new line of words is given before the page says how wide it is, in points.</summary>
    private const float NewTextWidth = 120F;

    /// <summary>The line width of a new outline, in points.</summary>
    private const float NewLineWidth = 2F;

    /// <summary>Half of a length.</summary>
    private const float HalfShare = 0.5F;

    /// <summary>The colour of a new outline, 0xRRGGBB: a dark blue.</summary>
    private const uint NewLineColour = 0x1F3A93;

    /// <summary>The colour of a new fill, 0xRRGGBB: a light blue.</summary>
    private const uint NewFillColour = 0xBBDEFB;

    /// <summary>How much of the page's width a new picture may take.</summary>
    private const float PictureShare = 0.4F;

    /// <summary>The colour of new text, 0xRRGGBB: black.</summary>
    private const uint NewTextColour = 0x000000;

    /// <summary>The words of a new line of text, which a double-click then retypes.</summary>
    private const string NewWords = "New text";

    /// <summary>The shortest a line of text on the page may be to be picked after it is added, in points.</summary>
    private const float PickTolerance = 3F;

    /// <summary>Makes the new object's description: its box in the middle of the page and the colours a new object starts with.</summary>
    /// <param name="kind">What to add.</param>
    /// <param name="size">The size of the page.</param>
    /// <param name="family">The font family of new text.</param>
    /// <param name="bold">Whether new text is bold.</param>
    /// <param name="italic">Whether new text is italic.</param>
    /// <returns>The draft.</returns>
    private static PageObjectDraft DraftFor(PageObjectDraftKind kind, PageSize size, PageTextFamily family, bool bold, bool italic)
    {
        var width = kind == PageObjectDraftKind.Text ? NewTextWidth : size.Width * NewShapeShare;
        var height = kind == PageObjectDraftKind.Text ? NewTextSize : width * NewShapeHeight;
        var box = new PageRect((size.Width - width) * HalfShare, (size.Height - height) * HalfShare, width, height);
        return kind switch
        {
            PageObjectDraftKind.Line => new(kind, box, false, 0, true, NewLineColour, NewLineWidth, string.Empty, 0F, PageTextFamily.Sans, false, false),
            PageObjectDraftKind.Text => new(kind, box, true, NewTextColour, false, 0, 0F, NewWords, NewTextSize, family, bold, italic),
            _ => new(kind, box, true, NewFillColour, true, NewLineColour, NewLineWidth, string.Empty, 0F, PageTextFamily.Sans, false, false),
        };
    }

    /// <summary>Adds text, shapes and pictures to the page.</summary>
    /// <param name="editing">The editing of the page's own text, pictures and shapes.</param>
    extension(PageContentEditViewModel editing)
    {
        /// <summary>Adds a new object in the middle of the current page, then picks it so its handles show.</summary>
        /// <param name="kind">What to add.</param>
        /// <returns><see langword="true"/> when Edit mode is on and the object was asked for.</returns>
        internal bool AddObject(PageObjectDraftKind kind)
        {
            if (!editing.IsEditing || editing.TextEdit is not null || editing.Editor is null)
            {
                return false;
            }

            var page = Math.Clamp(editing.Owner.CurrentPageIndex, 0, Math.Max(0, editing.Owner.Source.PageSizes.Length - 1));
            editing.Track(editing.AddDraft(page, DraftFor(kind, editing.Owner.Source.PageSizes[page], editing.NewTextFamily, editing.NewTextBold, editing.NewTextItalic)));
            return true;
        }

        /// <summary>Reads a picture file and places it on the current page, in the middle of it.</summary>
        /// <param name="editor">The page editor.</param>
        /// <param name="path">The picture file.</param>
        /// <returns>A cold signal that ends when the picture is placed or could not be.</returns>
        internal IObservable<RxVoid> PlacePicture(IPageContentEditor editor, string path)
        {
            var page = Math.Clamp(editing.Owner.CurrentPageIndex, 0, Math.Max(0, editing.Owner.Source.PageSizes.Length - 1));
            var size = editing.Owner.Source.PageSizes[page];
            var side = size.Width * PictureShare;
            var area = new PageRect((size.Width - side) * HalfShare, (size.Height - side) * HalfShare, side, side);
            return Signal.Start(() => File.ReadAllBytes(path), TaskPoolSequencer.Default)
                .SwitchMap(bytes => editing.Call(editor.AddPicture(page, area, bytes)))
                .SwitchMap(_ => editing.Reread(page))
                .Select(_ => editing.PictureAdded(page))
                .Catch<RxVoid, Exception>(editing.PictureFailed);
        }

        /// <summary>Picks the picture just added and says what was done.</summary>
        /// <param name="page">The page.</param>
        /// <returns>The completion value.</returns>
        private RxVoid PictureAdded(int page)
        {
            editing.Selected = editing.FindLast(page, PageObjectKind.Image);
            editing.Track(editing.LoadStyle());
            editing.Owner.ReportPageChange(page);
            editing.Status = UiText.Get("Added. Drag its handles to size it, or drag it to move it.");
            editing.MarksVersion++;
            return RxVoid.Default;
        }

        /// <summary>Says why the picture could not be placed, or passes on a failure that is not expected.</summary>
        /// <param name="error">The failure.</param>
        /// <returns>A signal that ends for an expected failure, or fails with the same error.</returns>
        private IObservable<RxVoid> PictureFailed(Exception error)
        {
            if (error is OperationCanceledException && editing.Lifetime.IsCancellationRequested)
            {
                return Signal.Return(RxVoid.Default);
            }

            if (error is not (InvalidDataException or IOException or InvalidOperationException or NotSupportedException or ArgumentOutOfRangeException))
            {
                return Signal.Throw<RxVoid>(error);
            }

            editing.Owner.SetNotice(LocalizedMessage.Literal($"{UiText.Get("That picture could not be read. Choose a PNG, JPEG, BMP or WebP file.")} {error.Message}"));
            return Signal.Return(RxVoid.Default);
        }

        /// <summary>Writes the new object, reads the page again and picks what was written.</summary>
        /// <param name="page">The page.</param>
        /// <param name="draft">What to add.</param>
        /// <returns>A cold signal that ends when the page is read again.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private IObservable<RxVoid> AddDraft(int page, in PageObjectDraft draft)
        {
            // A lambda cannot capture an in parameter, so the draft is copied once.
            var added = draft;
            return editing.Call(Required.Value(editing.Editor).Add(page, added))
                .SwitchMap(_ => editing.Reread(page))
                .Select(_ => editing.DraftAdded(page, added))
                .Catch<RxVoid, Exception>(editing.EditFailed);
        }

        /// <summary>Picks what was written and says what was done.</summary>
        /// <param name="page">The page.</param>
        /// <param name="draft">What was added.</param>
        /// <returns>The completion value.</returns>
        private RxVoid DraftAdded(int page, in PageObjectDraft draft)
        {
            editing.Selected = editing.FindNewest(page, draft);
            editing.Track(editing.LoadStyle());
            editing.Owner.ReportPageChange(page);
            editing.Status = UiText.Get("Added. Drag its handles to size it, or drag it to move it.");
            editing.MarksVersion++;
            return RxVoid.Default;
        }

        /// <summary>Finds the last object of a kind on a page, which is the one just added.</summary>
        /// <param name="page">The page.</param>
        /// <param name="kind">The kind.</param>
        /// <returns>The pick, or <see langword="null"/> when the page lists none.</returns>
        private PageObjectPick? FindLast(int page, PageObjectKind kind)
        {
            if (!editing.Pages.TryGetValue(page, out var objects))
            {
                return null;
            }

            for (var i = objects.Length - 1; i >= 0; i--)
            {
                if (objects[i].Kind == kind)
                {
                    return new(page, objects[i]);
                }
            }

            return null;
        }

        /// <summary>Finds the object just added: the last one of its kind that lies where the draft was put.</summary>
        /// <param name="page">The page.</param>
        /// <param name="draft">What was added.</param>
        /// <returns>The pick, or <see langword="null"/> when the page does not list it.</returns>
        private PageObjectPick? FindNewest(int page, in PageObjectDraft draft)
        {
            if (!editing.Pages.TryGetValue(page, out var objects))
            {
                return null;
            }

            var kind = draft.Kind == PageObjectDraftKind.Text ? PageObjectKind.Text : PageObjectKind.Drawing;
            for (var i = objects.Length - 1; i >= 0; i--)
            {
                var bounds = objects[i].Bounds;
                if (objects[i].Kind == kind && MathF.Abs(bounds.Left - draft.Bounds.Left) <= PickTolerance && MathF.Abs(bounds.Top - draft.Bounds.Top) <= draft.Bounds.Height)
                {
                    return new(page, objects[i]);
                }
            }

            return null;
        }
    }
}
