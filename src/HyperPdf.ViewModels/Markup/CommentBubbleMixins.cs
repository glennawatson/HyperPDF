// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Annotations;
using HyperPdf.Core.Geometry;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Opens, fills and saves the bubble beside a comment.</summary>
internal static class CommentBubbleMixins
{
    /// <summary>The side of a new sticky note's icon in points.</summary>
    private const float NoteIconSide = 20;

    /// <summary>The side of a comment indicator badge in points.</summary>
    private const float CommentBadgeSide = 14;

    /// <summary>How far a comment indicator badge overlaps the top-right corner of its annotation, in points.</summary>
    private const float CommentBadgeOverlap = 6;

    /// <summary>How far the badge stands above the comment's top, which keeps it between the lines of text.</summary>
    private const float CommentBadgeRise = 10;

    /// <summary>Determines whether an annotation can open an on-page comment bubble.</summary>
    /// <param name="annotation">The annotation.</param>
    /// <returns><see langword="true"/> when it can hold a note and replies.</returns>
    internal static bool CanShowBubble(PageAnnotation annotation)
    {
        ArgumentNullException.ThrowIfNull(annotation);
        return annotation.Kind is not (AnnotationKind.TextBox or AnnotationKind.Signature or AnnotationKind.Redaction);
    }

    /// <summary>Determines whether a non-note annotation has a comment that should show a speech-bubble badge on the page.</summary>
    /// <param name="annotation">The annotation.</param>
    /// <returns><see langword="true"/> when a badge should be drawn at its corner.</returns>
    internal static bool HasCommentBadge(PageAnnotation annotation)
    {
        ArgumentNullException.ThrowIfNull(annotation);
        return annotation.Contents.Length > 0
            && annotation.Kind is not (AnnotationKind.Note or AnnotationKind.TextBox or AnnotationKind.Callout or AnnotationKind.Stamp or AnnotationKind.Signature or AnnotationKind.Redaction);
    }

    /// <summary>Gets the page-space bounds of the speech-bubble badge drawn at the top-right corner of a commented annotation.</summary>
    /// <param name="annotation">The annotation.</param>
    /// <returns>The badge rectangle in page space.</returns>
    internal static PageRect CommentBadgeBounds(PageAnnotation annotation)
    {
        ArgumentNullException.ThrowIfNull(annotation);
        var bounds = annotation.Bounds;
        return new(bounds.Right - CommentBadgeOverlap, Math.Max(0, bounds.Top - CommentBadgeRise), CommentBadgeSide, CommentBadgeSide);
    }

    /// <summary>Finds a commented annotation whose badge is under a point, topmost first.</summary>
    /// <param name="annotations">The annotations on the page.</param>
    /// <param name="point">The point in page space.</param>
    /// <returns>The annotation whose badge was hit, or <see langword="null"/>.</returns>
    private static PageAnnotation? FindBadge(List<PageAnnotation> annotations, PagePoint point)
    {
        for (var i = annotations.Count - 1; i >= 0; i--)
        {
            var candidate = annotations[i];
            if (!HasCommentBadge(candidate))
            {
                continue;
            }

            var badge = CommentBadgeBounds(candidate);
            var grown = badge.Grown(AnnotationsViewModel.HitTolerance);
            if (grown.Contains(point))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>Opens, fills and saves the bubble beside a comment.</summary>
    /// <param name="comments">The comments of the open document.</param>
    extension(AnnotationsViewModel comments)
    {
        /// <summary>Appends the annotations on a page for drawing comment badges.</summary>
        /// <param name="page">The zero-based page index.</param>
        /// <param name="output">Receives the annotations on the page.</param>
        internal void GetPageAnnotations(int page, List<PageAnnotation> output)
        {
            ArgumentNullException.ThrowIfNull(output);
            output.Clear();
            if (comments.Editor is { } editor && (uint)page < (uint)comments.Owner.PageCount)
            {
                editor.GetAnnotations(page, output);
            }
        }

        /// <summary>Finds a commented annotation whose speech-bubble badge is under a point, topmost first.</summary>
        /// <param name="page">The zero-based page index.</param>
        /// <param name="point">The point in page space.</param>
        /// <returns>The annotation whose badge was hit, or <see langword="null"/>.</returns>
        internal PageAnnotation? HitTestCommentBadge(int page, PagePoint point)
        {
            if (comments.Editor is not { } editor)
            {
                return null;
            }

            comments.Scratch.Clear();
            editor.GetAnnotations(page, comments.Scratch);
            return FindBadge(comments.Scratch, point);
        }

        /// <summary>
        /// Determines whether a point is over a sticky note or a comment badge. The page's annotations are read once for both
        /// tests, and a page with none answers at once.
        /// </summary>
        /// <param name="page">The zero-based page index.</param>
        /// <param name="point">The point in page space.</param>
        /// <returns><see langword="true"/> when over a note or a comment badge.</returns>
        internal bool IsOverCommentTrigger(int page, PagePoint point)
        {
            if (comments.Editor is not { } editor)
            {
                return false;
            }

            comments.Scratch.Clear();
            editor.GetAnnotations(page, comments.Scratch);
            return comments.Scratch.Count > 0 && (FindBadge(comments.Scratch, point) is not null || CommentHitMixins.FindHit(comments.Scratch, point) is { Kind: AnnotationKind.Note });
        }

        /// <summary>Opens the on-page comment bubble for an existing annotation.</summary>
        /// <param name="annotation">The annotation.</param>
        /// <returns><see langword="true"/> when the bubble opened.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal bool OpenBubble(PageAnnotation? annotation) => comments.OpenBubble(annotation, false);

        /// <summary>Opens the on-page comment bubble for an existing annotation.</summary>
        /// <param name="annotation">The annotation.</param>
        /// <param name="startReply">Whether to open the reply box straight away.</param>
        /// <returns><see langword="true"/> when the bubble opened.</returns>
        internal bool OpenBubble(PageAnnotation? annotation, bool startReply)
        {
            if (annotation is null || !CanShowBubble(annotation) || comments.Editor is not { } editor)
            {
                return false;
            }

            _ = comments.CommitText();
            comments.Selected = annotation;
            var item = comments.CreateItem(editor, annotation, comments.Owner.GetPageDisplay(annotation.PageIndex));
            var heading = $"{item.Heading} · {item.AuthorName}";
            comments.BubbleNoteText = annotation.Contents;
            comments.BubbleReplyText = string.Empty;
            comments.IsReplyingInBubble = startReply;
            comments.ActiveBubble = new(annotation.PageIndex, annotation.Bounds, annotation.Color, heading, item.RepliesText, annotation, null);
            return true;
        }

        /// <summary>Opens the on-page comment bubble to place a new sticky note at a point on a page.</summary>
        /// <param name="page">The zero-based page index.</param>
        /// <param name="location">Where the note icon goes, in page space.</param>
        /// <returns><see langword="true"/> when the bubble opened.</returns>
        internal bool BeginNoteBubble(int page, PagePoint location)
        {
            if (!comments.CanAnnotate || (uint)page >= (uint)comments.Owner.PageCount)
            {
                return false;
            }

            _ = comments.CommitText();
            var bounds = new PageRect(location.X, location.Y, NoteIconSide, NoteIconSide);
            var heading = UiText.Format("New Note · Page {0}", comments.Owner.GetPageDisplay(page));
            comments.BubbleNoteText = string.Empty;
            comments.BubbleReplyText = string.Empty;
            comments.IsReplyingInBubble = false;
            comments.ActiveBubble = new(page, bounds, comments.Color, heading, string.Empty, null, location);
            return true;
        }

        /// <summary>Refreshes the open bubble when its annotation changed on the page.</summary>
        /// <param name="annotation">The annotation before the change.</param>
        internal void RefreshBubble(PageAnnotation annotation)
        {
            if (comments.ActiveBubble is not { Annotation: { } current } || current.PageIndex != annotation.PageIndex || current.Index != annotation.Index)
            {
                return;
            }

            if (comments.Find(annotation.PageIndex, annotation.Index) is { } updated && comments.Editor is { } editor)
            {
                var item = comments.CreateItem(editor, updated, comments.Owner.GetPageDisplay(updated.PageIndex));
                var heading = $"{item.Heading} · {item.AuthorName}";
                comments.ActiveBubble = new(updated.PageIndex, updated.Bounds, updated.Color, heading, item.RepliesText, updated, null);
            }
            else
            {
                comments.CloseBubble();
            }
        }

        /// <summary>Places a new sticky note from the open bubble and closes it.</summary>
        /// <param name="page">The page index.</param>
        /// <param name="location">The note location.</param>
        /// <returns><see langword="true"/> when handled.</returns>
        internal bool SaveNewNoteBubble(int page, PagePoint location)
        {
            var text = comments.BubbleNoteText.Trim();
            comments.CloseBubble();
            if (text.Length == 0 || comments.EditorForChange() is not { } editor)
            {
                return false;
            }

            var index = editor.AddNote(page, location, text, comments.Color);
            if (!comments.Added(page, index))
            {
                return false;
            }

            comments.Selected = comments.Find(page, index);
            return true;
        }

        /// <summary>Saves changed note text onto an existing annotation.</summary>
        /// <param name="annotation">The annotation.</param>
        internal void SaveExistingBubbleNote(PageAnnotation annotation)
        {
            if (!string.Equals(
                comments.BubbleNoteText,
                annotation.Contents,
                StringComparison.Ordinal)
                && comments.EditorForChange()?.SetContents(annotation.PageIndex, annotation.Index, comments.BubbleNoteText) == true)
            {
                comments.Record(new AnnotationContentsChanged(annotation.PageIndex, annotation.Index, annotation.Contents, comments.BubbleNoteText));
            }
        }
    }
}
