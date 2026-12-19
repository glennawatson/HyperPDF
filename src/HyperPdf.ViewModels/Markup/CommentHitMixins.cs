// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Annotations;
using HyperPdf.Core.Geometry;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Finds the comment at a point or in a place.</summary>
internal static class CommentHitMixins
{
    /// <summary>Finds the annotation under a point in a page's annotations, topmost first.</summary>
    /// <param name="annotations">The annotations on the page.</param>
    /// <param name="point">The point in page space.</param>
    /// <returns>The annotation, or <see langword="null"/>.</returns>
    internal static PageAnnotation? FindHit(List<PageAnnotation> annotations, PagePoint point)
    {
        // Where annotations overlap the smallest one wins (the topmost on a tie), so a big shape never hides what is inside it.
        PageAnnotation? best = null;
        var bestArea = float.MaxValue;
        for (var i = annotations.Count - 1; i >= 0; i--)
        {
            var candidate = annotations[i];
            if (!IsHit(candidate, point))
            {
                continue;
            }

            var area = candidate.Bounds.Width * candidate.Bounds.Height;
            if (area >= bestArea)
            {
                continue;
            }

            best = candidate;
            bestArea = area;
        }

        return best;
    }

    /// <summary>
    /// Determines whether a point picks an annotation. An unfilled closed shape is picked only near its outline, so the
    /// empty inside leaves the text and annotations under it reachable.
    /// </summary>
    /// <param name="annotation">The annotation.</param>
    /// <param name="point">The point in page space.</param>
    /// <returns><see langword="true"/> when the point picks it.</returns>
    private static bool IsHit(PageAnnotation annotation, PagePoint point)
    {
        var bounds = annotation.Bounds;
        var grown = bounds.Grown(AnnotationsViewModel.HitTolerance);
        if (!grown.Contains(point))
        {
            return false;
        }

        if (annotation.Kind is not (AnnotationKind.Rectangle or AnnotationKind.Ellipse or AnnotationKind.Polygon or AnnotationKind.Cloud))
        {
            return true;
        }

        var band = AnnotationsViewModel.HitTolerance + annotation.LineWidth;
        var inner = PageRect.FromEdges(bounds.Left + band, bounds.Top + band, bounds.Right - band, bounds.Bottom - band);
        return inner.Right <= inner.Left || inner.Bottom <= inner.Top || !inner.Contains(point);
    }

    /// <summary>Finds the comment at a point or in a place.</summary>
    /// <param name="comments">The comments of the open document.</param>
    extension(AnnotationsViewModel comments)
    {
        /// <summary>Reads one annotation as it is now.</summary>
        /// <param name="page">The page.</param>
        /// <param name="index">The annotation index.</param>
        /// <returns>The annotation, or <see langword="null"/> when there is none at that index.</returns>
        internal PageAnnotation? Find(int page, int index)
        {
            if (comments.Editor is not { } editor)
            {
                return null;
            }

            comments.Scratch.Clear();
            editor.GetAnnotations(page, comments.Scratch);
            foreach (var annotation in comments.Scratch)
            {
                if (annotation.Index == index)
                {
                    return annotation;
                }
            }

            return null;
        }

        /// <summary>Finds the annotation under a point, topmost first.</summary>
        /// <param name="page">The page.</param>
        /// <param name="point">The point in page space.</param>
        /// <returns>The annotation, or <see langword="null"/>.</returns>
        internal PageAnnotation? HitTest(int page, PagePoint point)
        {
            if (comments.Editor is not { } editor)
            {
                return null;
            }

            comments.Scratch.Clear();
            editor.GetAnnotations(page, comments.Scratch);
            return FindHit(comments.Scratch, point);
        }
    }
}
