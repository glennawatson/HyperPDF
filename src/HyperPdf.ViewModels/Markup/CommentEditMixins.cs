// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Changes, moves and removes comments, and keeps each change so it can be undone.</summary>
internal static class CommentEditMixins
{
    /// <summary>The smallest side, in points, a resized annotation keeps.</summary>
    private const float MinSide = 4;

    /// <summary>Determines whether a kind is drawn in the deeper tone of the chosen colour.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns><see langword="false"/> for highlights, notes and other light marks.</returns>
    internal static bool UsesDeepTone(AnnotationKind kind) =>
        kind is not (AnnotationKind.Highlight or AnnotationKind.Underline or AnnotationKind.StrikeOut or AnnotationKind.Squiggly or AnnotationKind.Note or AnnotationKind.Other);

    /// <summary>Changes, moves and removes comments, and keeps each change so it can be undone.</summary>
    /// <param name="comments">The comments of the open document.</param>
    extension(AnnotationsViewModel comments)
    {
        /// <summary>Changes an annotation's colour.</summary>
        /// <param name="annotation">The annotation.</param>
        /// <param name="color">The colour.</param>
        internal void Recolor(PageAnnotation annotation, uint color)
        {
            ArgumentNullException.ThrowIfNull(annotation);
            if (annotation.Color != color && comments.EditorForChange()?.SetColor(annotation.PageIndex, annotation.Index, color) == true)
            {
                comments.Record(new AnnotationRecolored(annotation.PageIndex, annotation.Index, annotation.Color, color));
            }
        }

        /// <summary>Changes the line width of a drawing, line or shape.</summary>
        /// <param name="annotation">The annotation.</param>
        /// <param name="width">The width in points.</param>
        /// <returns><see langword="true"/> when changed.</returns>
        internal bool Restyle(PageAnnotation annotation, float width)
        {
            ArgumentNullException.ThrowIfNull(annotation);
            if (annotation.LineWidth <= 0 || Math.Abs(annotation.LineWidth - width) < float.Epsilon || comments.EditorForChange()?.SetLineWidth(annotation.PageIndex, annotation.Index, width) != true)
            {
                return false;
            }

            comments.Record(new AnnotationLineWidthChanged(annotation.PageIndex, annotation.Index, annotation.LineWidth, width));
            return true;
        }

        /// <summary>Changes the text size of a text box or callout written here.</summary>
        /// <param name="annotation">The annotation.</param>
        /// <param name="fontSize">The size in points.</param>
        /// <returns><see langword="true"/> when changed.</returns>
        internal bool Resize(PageAnnotation annotation, float fontSize)
        {
            ArgumentNullException.ThrowIfNull(annotation);
            if (annotation.FontSize <= 0 || Math.Abs(annotation.FontSize - fontSize) < float.Epsilon
                || comments.EditorForChange()?.SetFontSize(annotation.PageIndex, annotation.Index, fontSize) != true)
            {
                return false;
            }

            comments.Record(new AnnotationFontSizeChanged(annotation.PageIndex, annotation.Index, annotation.FontSize, fontSize));
            return true;
        }

        /// <summary>
        /// Moves or resizes an annotation. Repeated small moves of the same annotation, such as arrow key presses, can be
        /// merged so one undo puts it back where it started.
        /// </summary>
        /// <param name="annotation">The annotation.</param>
        /// <param name="bounds">The new bounds in page space.</param>
        /// <param name="merge">Whether to merge with a move of the same annotation just before.</param>
        /// <returns><see langword="true"/> when moved.</returns>
        internal bool Move(PageAnnotation annotation, PageRect bounds, bool merge)
        {
            ArgumentNullException.ThrowIfNull(annotation);
            if (!annotation.IsMovable || bounds.Width < MinSide || bounds.Height < MinSide || bounds == annotation.Bounds)
            {
                return false;
            }

            // A text box made wider or narrower wraps its text to the new width instead of stretching it.
            if (comments.RewrapTextBox(annotation, bounds))
            {
                return true;
            }

            if (comments.EditorForChange() is not { } editor || !editor.SetBounds(annotation.PageIndex, annotation.Index, bounds))
            {
                return false;
            }

            comments.History.RecordMove(annotation.PageIndex, annotation.Index, annotation.Bounds, bounds, merge);
            comments.UpdateHistoryState();
            comments.Edited(annotation.PageIndex);
            comments.RefreshSelected(annotation);
            return true;
        }

        /// <summary>Records a review status for a comment.</summary>
        /// <param name="annotation">The comment.</param>
        /// <param name="state">The status.</param>
        /// <returns><see langword="true"/> when recorded.</returns>
        internal bool SetStatus(PageAnnotation annotation, ReviewState state)
        {
            ArgumentNullException.ThrowIfNull(annotation);
            return comments.EditorForChange() is { } editor && comments.Added(annotation.PageIndex, editor.AddReply(annotation.PageIndex, annotation.Index, string.Empty, state));
        }

        /// <summary>Applies the new note text, and records the change.</summary>
        /// <param name="annotation">The annotation.</param>
        /// <param name="text">The text typed, or <see langword="null"/> when the question was given up.</param>
        /// <returns>The completion value.</returns>
        internal RxVoid NoteEdited(PageAnnotation annotation, string? text)
        {
            if (text is not null && !string.Equals(text, annotation.Contents, StringComparison.Ordinal)
                && comments.EditorForChange()?.SetContents(annotation.PageIndex, annotation.Index, text) == true)
            {
                comments.Record(new AnnotationContentsChanged(annotation.PageIndex, annotation.Index, annotation.Contents, text));
            }

            return RxVoid.Default;
        }

        /// <summary>Adds the reply typed.</summary>
        /// <param name="annotation">The comment.</param>
        /// <param name="text">The reply typed, or <see langword="null"/> when the question was given up.</param>
        /// <returns>The completion value.</returns>
        internal RxVoid Replied(PageAnnotation annotation, string? text)
        {
            if (!string.IsNullOrWhiteSpace(text) && comments.EditorForChange() is { } editor)
            {
                _ = comments.Added(annotation.PageIndex, editor.AddReply(annotation.PageIndex, annotation.Index, text, ReviewState.None));
            }

            return RxVoid.Default;
        }

        /// <summary>
        /// Gets the editor for a change, recording the comment author on it. A different editor than last time means the
        /// document was reopened, so the old history no longer applies and is forgotten.
        /// </summary>
        /// <returns>The editor, or <see langword="null"/> when the document cannot be edited.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal IAnnotationEditor? EditorForChange() => DocumentFeature<IAnnotationEditor>.Get(comments.DocumentForChange());

        /// <summary>Gets and prepares the document used for annotation changes.</summary>
        /// <returns>The prepared document, or <see langword="null"/> when it cannot be edited.</returns>
        internal IDocument? DocumentForChange()
        {
            if (comments.Owner.TryGetDocument() is not { } document
                || DocumentFeature<IAnnotationEditor>.Get(document) is not { } editor)
            {
                return null;
            }

            _ = comments.PrepareEditorForChange(editor);
            return document;
        }

        /// <summary>Records an added annotation for undo and redraws its page.</summary>
        /// <param name="page">The page.</param>
        /// <param name="index">The new index, or -1.</param>
        /// <returns><see langword="true"/> when one was added.</returns>
        internal bool Added(int page, int index)
        {
            if (index < 0)
            {
                return false;
            }

            comments.Record(new AnnotationAdded(page, index));
            return true;
        }

        /// <summary>Records a change for undo, then redraws its page and refreshes the pick.</summary>
        /// <param name="change">The change.</param>
        internal void Record(AnnotationChange change)
        {
            if (comments.Group is { } group)
            {
                comments.Group = new([.. group.Changes, change]);
            }
            else
            {
                comments.History.Record(change);
                comments.UpdateHistoryState();
            }

            comments.Edited(change.PageIndex);
            if (comments.Selected is { } selected)
            {
                comments.RefreshSelected(selected);
            }
        }

        /// <summary>Starts recording the changes of one action together.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void BeginGroup() => comments.Group = new([]);

        /// <summary>Records the changes of the action as one step, so a single undo reverses all of them.</summary>
        internal void EndGroup()
        {
            var group = comments.Group;
            comments.Group = null;
            if (group is not { Changes.Length: > 0 })
            {
                return;
            }

            comments.History.Record(group.Changes.Length == 1 ? group.Changes[0] : new AnnotationChangeGroup(group.Changes));
            comments.UpdateHistoryState();
        }

        /// <summary>Shows whether there is anything to undo or redo.</summary>
        internal void UpdateHistoryState()
        {
            comments.CanUndo = comments.History.CanUndo;
            comments.CanRedo = comments.History.CanRedo;
        }

        /// <summary>Redraws each page a change touched, and reads the pick again.</summary>
        /// <param name="change">The change undone or redone.</param>
        internal void Replayed(AnnotationChange change)
        {
            var pages = new SortedSet<int>();
            change.AddPages(pages);
            foreach (var page in pages)
            {
                comments.Edited(page);
            }

            if (comments.Selected is { } selected)
            {
                comments.RefreshSelected(selected);
            }
        }

        /// <summary>Prepares an editor and resets history when its document changes.</summary>
        /// <param name="editor">The editor.</param>
        /// <returns>The prepared editor.</returns>
        private IAnnotationEditor PrepareEditorForChange(IAnnotationEditor editor)
        {
            if (!ReferenceEquals(editor, comments.HistoryEditor))
            {
                comments.History.Clear();
                comments.HistoryEditor = editor;
                comments.UpdateHistoryState();
            }

            editor.Author = comments.Owner.CommentAuthor;
            return editor;
        }

        /// <summary>Reads the picked annotation again after a change, or drops the pick when it was removed.</summary>
        /// <param name="annotation">The annotation that was picked.</param>
        private void RefreshSelected(PageAnnotation annotation)
        {
            if (comments.Selected is { } selected && selected.PageIndex == annotation.PageIndex && selected.Index == annotation.Index)
            {
                comments.Selected = comments.Find(annotation.PageIndex, annotation.Index);
            }

            comments.RefreshBubble(annotation);
        }
    }
}
