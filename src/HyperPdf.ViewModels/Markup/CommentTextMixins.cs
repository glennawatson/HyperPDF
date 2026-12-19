// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core;
using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPdf.Core.Text;
using HyperPdf.Core.Text.Fonts;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Extensions;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Types, formats and places the text boxes of the comments.</summary>
internal static class CommentTextMixins
{
    /// <summary>How far an edit may move or widen a box, in points, and still count as the same place.</summary>
    private const float PlaceTolerance = 0.5F;

    /// <summary>Gets the value of a named choice, or a fallback.</summary>
    /// <param name="choices">The choices.</param>
    /// <param name="name">The name.</param>
    /// <param name="fallback">The fallback.</param>
    /// <returns>The value.</returns>
    internal static float ValueOf(ReadOnlySpan<LineSpacingOption> choices, string name, float fallback)
    {
        foreach (var (choiceName, value) in choices)
        {
            if (string.Equals(choiceName, name, StringComparison.Ordinal))
            {
                return value;
            }
        }

        return fallback;
    }

    /// <summary>Determines whether an edit leaves a text box as it was.</summary>
    /// <param name="boxes">The text box editor.</param>
    /// <param name="old">The text box.</param>
    /// <param name="change">The edit, its text and format.</param>
    /// <returns><see langword="true"/> when nothing changed.</returns>
    private static bool IsUnchanged(ITextBoxEditor boxes, PageAnnotation old, TextEditChange change) =>
        boxes.GetTextBox(old.PageIndex, old.Index) is { } before
        && string.Equals(
        before.Text,
        change.Text,
        StringComparison.Ordinal)
        && before.Format == change.Format
        && Math.Abs(before.WrapWidth - change.Edit.WrapWidth) < PlaceTolerance;

    /// <summary>Types, formats and places the text boxes of the comments.</summary>
    /// <param name="comments">The comments of the open document.</param>
    extension(AnnotationsViewModel comments)
    {
        /// <summary>Gets how far below the top of the text being typed its first baseline will be written, in points.</summary>
        /// <returns>The baseline's depth, or <see cref="float.NaN"/> when it is not known.</returns>
        internal float GetTypedTextBaseline() => comments.TextBoxes?.GetFirstBaseline(comments.EditingText ?? string.Empty, comments.CurrentTextFormat) ?? float.NaN;

        /// <summary>Offers the installed font families, with or without the preview only ones as the preference says.</summary>
        internal void RefreshFontFamilies()
        {
            var catalog = comments.Owner.Services.FontCatalog;
            var families = comments.Owner.ShowPreviewOnlyFonts ? catalog.AllFamilies : catalog.Families;
            if (!ReferenceEquals(families, comments.FontFamilies))
            {
                comments.FontFamilies = families;
            }
        }

        /// <summary>
        /// Starts typing new text with a caret at a point. The point is the middle of the first line, so the text sits
        /// where the click was; any text being typed elsewhere is kept first.
        /// </summary>
        /// <param name="page">The page.</param>
        /// <param name="point">The point clicked, in page space.</param>
        /// <param name="wrapWidth">The width lines wrap at, or 0 for a box that grows as text is typed.</param>
        /// <returns><see langword="true"/> when typing started.</returns>
        internal bool BeginText(int page, PagePoint point, float wrapWidth)
        {
            _ = comments.CommitText();
            if (DocumentFeature<ITextBoxEditor>.Get(comments.DocumentForChange()) is not
                {
                })
            {
                return false;
            }

            // Text placed freely is running text, even after typing into a row of character boxes.
            comments.LoadingFormat = true;
            comments.CombCells = 0;
            comments.LoadingFormat = false;
            var lineHeight = comments.FontSize * comments.LineSpacing;
            comments.EditingText = string.Empty;
            comments.TextEdit = new(page, new(point.X, point.Y - (lineHeight * AnnotationsViewModel.Half)), Math.Max(wrapWidth, 0), null);
            return true;
        }

        /// <summary>Starts typing in a box of a given place and size, such as a field found on a flat form.</summary>
        /// <param name="page">The page.</param>
        /// <param name="location">The box's top-left corner.</param>
        /// <param name="wrapWidth">The box's width, or 0.</param>
        /// <returns><see langword="true"/> when typing started.</returns>
        internal bool BeginTextAt(int page, PagePoint location, float wrapWidth)
        {
            _ = comments.CommitText();
            if (DocumentFeature<ITextBoxEditor>.Get(comments.DocumentForChange()) is not
                {
                })
            {
                return false;
            }

            comments.EditingText = string.Empty;
            comments.TextEdit = new(page, location, Math.Max(wrapWidth, 0), null);
            return true;
        }

        /// <summary>Edits a text box where it is: its text goes into the editor and its format into the format controls.</summary>
        /// <param name="annotation">The text box.</param>
        /// <returns><see langword="true"/> when editing started.</returns>
        internal bool EditText(PageAnnotation? annotation)
        {
            if (annotation is not { Kind: AnnotationKind.TextBox } || ReferenceEquals(comments.TextEdit?.Replacing, annotation))
            {
                return false;
            }

            _ = comments.CommitText();
            if (DocumentFeature<ITextBoxEditor>.Get(comments.DocumentForChange()) is not
                {
                } boxes || comments.Find(annotation.PageIndex, annotation.Index) is not { } current
                || boxes.GetTextBox(current.PageIndex, current.Index) is not { } content)
            {
                return false;
            }

            comments.LoadFormat(content.Format);
            comments.Selected = current;
            comments.EditingText = content.Text;
            comments.TextEdit = new(current.PageIndex, new(content.Bounds.Left, content.Bounds.Top), content.WrapWidth, current);
            return true;
        }

        /// <summary>Writes the typed text and closes the editor. Blank new text writes nothing; blanking a text box removes it.</summary>
        /// <returns><see langword="true"/> when the document changed.</returns>
        internal bool CommitText()
        {
            if (comments.TextEdit is not { } edit)
            {
                return false;
            }

            var text = comments.EditingText;
            comments.TextEdit = null;
            comments.EditingText = string.Empty;
            if (DocumentFeature<ITextBoxEditor>.Get(comments.DocumentForChange()) is not
                {
                } boxes)
            {
                return false;
            }

            var format = comments.CurrentTextFormat;
            if (edit.Replacing is { } old)
            {
                return !IsUnchanged(boxes, old, new(edit, text, format)) && comments.Replace(old, new(edit.Location, edit.WrapWidth), text, format);
            }

            var index = string.IsNullOrWhiteSpace(text) ? -1 : boxes.AddTextBox(edit.Page, edit.Location, edit.WrapWidth, text, format);
            if (!comments.Added(edit.Page, index))
            {
                return false;
            }

            comments.Selected = comments.Find(edit.Page, index);
            return true;
        }

        /// <summary>Closes the editor without changing the document.</summary>
        internal void CancelText()
        {
            comments.TextEdit = null;
            comments.EditingText = string.Empty;
        }

        /// <summary>Applies the format controls to the picked text box, writing it again in the new format.</summary>
        /// <returns><see langword="true"/> when it changed.</returns>
        internal bool ReformatSelected()
        {
            if (comments.TextEdit is not null || comments.Selected is not { Kind: AnnotationKind.TextBox } selected || comments.TextBoxes is not { } boxes
                || boxes.GetTextBox(selected.PageIndex, selected.Index) is not { } content)
            {
                return false;
            }

            var format = comments.CurrentTextFormat;
            return content.Format != format && comments.Replace(selected, new(new(content.Bounds.Left, content.Bounds.Top), content.WrapWidth), content.Text, format);
        }

        /// <summary>Moves a text box, or when its width changes, wraps its text to the new width.</summary>
        /// <param name="annotation">The text box.</param>
        /// <param name="bounds">The new bounds.</param>
        /// <returns><see langword="true"/> when it was written again; <see langword="false"/> when a plain move will do.</returns>
        internal bool RewrapTextBox(PageAnnotation annotation, PageRect bounds)
        {
            if (annotation.Kind != AnnotationKind.TextBox || Math.Abs(bounds.Width - annotation.Bounds.Width) < PlaceTolerance
                || comments.TextBoxes is not { } boxes || boxes.GetTextBox(annotation.PageIndex, annotation.Index) is not { } content)
            {
                return false;
            }

            return comments.Replace(annotation, new(new(bounds.Left, bounds.Top), bounds.Width), content.Text, content.Format);
        }

        /// <summary>Applies the settings of the text properties dialog.</summary>
        /// <param name="edit">The text being typed, or <see langword="null"/>.</param>
        /// <param name="target">The picked annotation when no text is being typed.</param>
        /// <param name="content">The picked text box, or <see langword="null"/>.</param>
        /// <param name="properties">The dialog's settings.</param>
        /// <returns>The completion value.</returns>
        internal RxVoid PropertiesAccepted(TextEditSession? edit, PageAnnotation? target, TextBoxContent? content, TextPropertiesViewModel properties)
        {
            var format = properties.ToFormat();
            var wrap = (float)Math.Max(properties.WrapWidth, 0);
            comments.LoadFormat(format);
            if (edit is not null)
            {
                comments.EditingText = properties.Text;
                comments.TextEdit = ReferenceEquals(comments.TextEdit, edit) ? edit with { WrapWidth = wrap } : comments.TextEdit;
                return RxVoid.Default;
            }

            var box = Required.Value(content);
            _ = comments.Replace(Required.Value(target), new(new(box.Bounds.Left, box.Bounds.Top), wrap), properties.Text, format);
            return RxVoid.Default;
        }

        /// <summary>Fills the text properties dialog from the text being typed, or else from a picked text box.</summary>
        /// <param name="edit">The text being typed, or <see langword="null"/>.</param>
        /// <param name="content">The picked text box, or <see langword="null"/>.</param>
        /// <returns>The dialog's settings, or <see langword="null"/> when there is no text to show.</returns>
        internal TextPropertiesViewModel? PropertiesFor(TextEditSession? edit, TextBoxContent? content)
        {
            if (edit is not null)
            {
                return new(comments.EditingText, comments.CurrentTextFormat, edit.WrapWidth, comments.FontFamilies) { PageFontFamilies = comments.Owner.Services.PageFontFamilies };
            }

            return content is null ? null : new(content.Text, content.Format, content.WrapWidth, comments.FontFamilies) { PageFontFamilies = comments.Owner.Services.PageFontFamilies };
        }

        /// <summary>Reads the formats' changes and the pick, applying format changes to the picked text box.</summary>
        /// <returns>The subscriptions.</returns>
        internal IDisposable[] WatchTextFormat() =>
        [

            // The format controls rewrite the picked text box, so they are followed only while a text box is picked. Most tabs
            // never pick one, and following ten properties for each of them is work every open would pay for.
            comments.WhenChanged(static x => x.Selected)
                .Select(static picked => picked is { Kind: AnnotationKind.TextBox })
                .DistinctUntilChanged()
                .SwitchMap(boxPicked => boxPicked ? comments.FormatChanges() : Signal.Never<RxVoid>())
                .WhereWith(
                comments,
                static (annotations, _) => !annotations.LoadingFormat)
                .SubscribeSafe(_ => comments.ReformatSelected(), ErrorTrace.Write),
            comments.WhenChanged(static x => x.Selected).Skip(1).SubscribeSafe(comments.LoadSelectedFormat, ErrorTrace.Write)
        ];

        /// <summary>Reads the installed font families off the UI thread, then offers them.</summary>
        /// <returns>A cold signal that ends once the font families are offered.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal IObservable<RxVoid> LoadFontFamilies() =>
            Signal.Start(() => comments.Owner.Services.FontCatalog, TaskPoolSequencer.Default)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Select(_ => comments.FontFamiliesLoaded());

        /// <summary>Chooses an alignment, keeping one always chosen.</summary>
        /// <param name="on">Whether its button was turned on.</param>
        /// <param name="alignment">The alignment.</param>
        internal void Align(bool on, TextBoxAlignment alignment)
        {
            if (on)
            {
                comments.TextAlignment = alignment;
            }
        }

        /// <summary>Follows the format controls: one value for each change to the font, the style, the layout or the comb cells.</summary>
        /// <returns>The changes, without the values the controls hold now.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private IObservable<RxVoid> FormatChanges() =>
            Signal.Merge(
                comments.WhenChanged(static x => x.FontFamily, static x => x.FontSize, static x => x.TextColor, static (_, _, _) => RxVoid.Default).Skip(1),
                comments.WhenChanged(static x => x.IsBold, static x => x.IsItalic, static x => x.IsUnderline, static (_, _, _) => RxVoid.Default).Skip(1),
                comments.WhenChanged(static x => x.TextAlignment, static x => x.LineSpacing, static x => x.CharacterSpacing, static (_, _, _) => RxVoid.Default).Skip(1),
                comments.WhenChanged(static x => x.CombCells).Skip(1).AsSignal());

        /// <summary>Offers the font families once the catalogue is read.</summary>
        /// <returns>The completion value.</returns>
        private RxVoid FontFamiliesLoaded()
        {
            comments.RefreshFontFamilies();
            return RxVoid.Default;
        }

        /// <summary>Shows a picked text box's format in the format controls.</summary>
        /// <param name="selected">The pick.</param>
        private void LoadSelectedFormat(PageAnnotation? selected)
        {
            if (comments.TextEdit is null && selected is { Kind: AnnotationKind.TextBox } && comments.TextBoxes?.GetTextBox(selected.PageIndex, selected.Index) is { } content)
            {
                comments.LoadFormat(content.Format);
            }
        }

        /// <summary>Puts a format into the format controls without applying it back.</summary>
        /// <param name="format">The format.</param>
        private void LoadFormat(TextFormat format)
        {
            comments.LoadingFormat = true;
            try
            {
                comments.FontFamily = format.FontFamily;
                comments.FontSize = format.FontSize;
                comments.TextColor = format.Color;
                comments.IsBold = format.IsBold;
                comments.IsItalic = format.IsItalic;
                comments.IsUnderline = format.IsUnderline;
                comments.TextAlignment = format.Alignment;
                comments.LineSpacing = format.LineSpacing;
                comments.CharacterSpacing = format.CharacterSpacing;
                comments.CombCells = format.CombCells;
            }
            finally
            {
                comments.LoadingFormat = false;
            }
        }

        /// <summary>Replaces a text box with new text, format or place, as one undoable step.</summary>
        /// <param name="old">The text box.</param>
        /// <param name="place">The new box's top-left corner and wrap width.</param>
        /// <param name="text">The new text; blank text removes the box.</param>
        /// <param name="format">The new format.</param>
        /// <returns><see langword="true"/> when the document changed.</returns>
        private bool Replace(PageAnnotation old, TextBoxPlacement place, string text, TextFormat format)
        {
            var document = comments.DocumentForChange();
            if (document is null
                || DocumentFeature<IAnnotationEditor>.Get(document) is not { } editor
                || DocumentFeature<ITextBoxEditor>.Get(document) is not { } boxes)
            {
                return false;
            }

            var page = old.PageIndex;
            comments.BeginGroup();
            var changed = false;
            if (editor.SetRemoved(page, old.Index, true))
            {
                comments.Record(new AnnotationDeleted(page, old.Index));
                changed = true;
            }

            var index = string.IsNullOrWhiteSpace(text) ? -1 : boxes.AddTextBox(page, place.Location, place.WrapWidth, text, format);
            changed |= comments.Added(page, index);
            comments.EndGroup();
            comments.Selected = index >= 0 ? comments.Find(page, index) : null;
            return changed;
        }
    }
}
