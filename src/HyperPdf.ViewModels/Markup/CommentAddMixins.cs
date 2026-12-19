// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Adds marks, notes, shapes and signatures to the pages.</summary>
internal static class CommentAddMixins
{
    /// <summary>The coordinates stored for each drawn signature point.</summary>
    private const int PointCoordinates = 2;

    /// <summary>The line width of signatures and kept measurements, in points.</summary>
    private const float InkWidth = 1.5F;

    /// <summary>The size of a kept measurement's label.</summary>
    private const float MeasurementTextSize = 9;

    /// <summary>The longest side of a picture stamp when placed, in points.</summary>
    private const float PictureStampSide = 144;

    /// <summary>Writes a typed mark's text at the size that fills its bounds, as a signature.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="page">The page.</param>
    /// <param name="bounds">Where the mark goes.</param>
    /// <param name="mark">The typed mark.</param>
    /// <returns>The new annotation's index, or -1.</returns>
    private static int AddTypedMark(IAnnotationEditor editor, int page, PageRect bounds, SignatureMark mark)
    {
        var size = (float)SignatureMarkLayout.TypedFontSize(bounds.Height);
        return editor.AddText(page, new(bounds.Left, bounds.Top), mark.Text, size, AnnotationColors.Ink, AnnotationKind.Signature);
    }

    /// <summary>Draws a drawn mark's strokes, scaled into its bounds, as a signature.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="page">The page.</param>
    /// <param name="bounds">Where the mark goes.</param>
    /// <param name="mark">The drawn mark.</param>
    /// <returns>The new annotation's index, or -1.</returns>
    private static int AddDrawnMark(IAnnotationEditor editor, int page, PageRect bounds, SignatureMark mark)
    {
        var count = mark.Points.Length / PointCoordinates;
        var points = ArrayPool<PagePoint>.Shared.Rent(count);
        try
        {
            SignatureMarkLayout.MapPoints(mark, bounds, points);
            return editor.AddInk(page, points.AsSpan(0, count), mark.StrokeLengths.Span, AnnotationColors.Ink, InkWidth, AnnotationKind.Signature);
        }
        finally
        {
            ArrayPool<PagePoint>.Shared.Return(points);
        }
    }

    /// <summary>Adds marks, notes, shapes and signatures to the pages.</summary>
    /// <param name="comments">The comments of the open document.</param>
    extension(AnnotationsViewModel comments)
    {
        /// <summary>Draws a shape between two points in the deeper tone of the chosen colour, at the chosen line width.</summary>
        /// <param name="page">The page.</param>
        /// <param name="kind">The shape.</param>
        /// <param name="start">Where the drag started.</param>
        /// <param name="end">Where it ended.</param>
        /// <returns><see langword="true"/> when added.</returns>
        internal bool AddShape(int page, AnnotationKind kind, PagePoint start, PagePoint end) =>
            comments.EditorForChange() is { } editor && comments.Added(page, editor.AddShape(page, kind, start, end, AnnotationColors.Deep(comments.Color), comments.LineWidth));

        /// <summary>Draws a polygon, cloud or connected lines through points in the deeper tone of the chosen colour.</summary>
        /// <param name="page">The page.</param>
        /// <param name="kind">The shape.</param>
        /// <param name="vertices">The corners.</param>
        /// <returns><see langword="true"/> when added.</returns>
        internal bool AddPolygon(int page, AnnotationKind kind, ReadOnlySpan<PagePoint> vertices) =>
            comments.EditorForChange() is { } editor && comments.Added(page, editor.AddPolygon(page, kind, vertices, AnnotationColors.Deep(comments.Color), comments.LineWidth));

        /// <summary>Places the chosen stamp, or the chosen picture, at a point in the deeper tone of the chosen colour.</summary>
        /// <param name="page">The page.</param>
        /// <param name="location">The stamp's top-left corner.</param>
        /// <returns><see langword="true"/> when placed.</returns>
        internal bool AddStamp(int page, PagePoint location)
        {
            if (comments.EditorForChange() is not { } editor)
            {
                return false;
            }

            if (comments.Picture is not { } picture)
            {
                return !string.IsNullOrWhiteSpace(comments.StampLabel) && comments.Added(page, editor.AddStamp(page, location, comments.StampLabel, AnnotationColors.Deep(comments.Color)));
            }

            var scale = PictureStampSide / Math.Max(picture.Width, picture.Height);
            var bounds = new PageRect(location.X, location.Y, picture.Width * scale, picture.Height * scale);
            return comments.Added(page, editor.AddImageStamp(page, bounds, picture.Pixels.Span, picture.Width, picture.Height));
        }

        /// <summary>Marks the given lines of text on each page; marks over several pages are undone together.</summary>
        /// <param name="kind">The markup kind.</param>
        /// <param name="linesByPage">The selected line rectangles by page.</param>
        /// <param name="color">The colour.</param>
        /// <returns><see langword="true"/> when anything was marked.</returns>
        internal bool MarkText(AnnotationKind kind, IReadOnlyDictionary<int, List<PageRect>> linesByPage, uint color)
        {
            ArgumentNullException.ThrowIfNull(linesByPage);
            if (comments.EditorForChange() is not { } editor)
            {
                return false;
            }

            var marked = false;
            comments.BeginGroup();
            foreach (var (page, lines) in linesByPage)
            {
                if (lines.Count == 0)
                {
                    continue;
                }

                marked |= comments.Added(page, editor.AddMarkup(page, kind, System.Runtime.InteropServices.CollectionsMarshal.AsSpan(lines), color, string.Empty));
            }

            comments.EndGroup();
            return marked;
        }

        /// <summary>Adds a freehand drawing in the deeper tone of the chosen colour, or a drawn signature in ink.</summary>
        /// <param name="page">The page.</param>
        /// <param name="points">The points, stroke after stroke.</param>
        /// <param name="strokeLengths">The number of points in each stroke.</param>
        /// <param name="kind">Ink, signature, or a freehand highlight, which uses the chosen colour as it is on a wide pen.</param>
        /// <returns><see langword="true"/> when added.</returns>
        internal bool AddInk(int page, ReadOnlySpan<PagePoint> points, ReadOnlySpan<int> strokeLengths, AnnotationKind kind)
        {
            var color = kind switch
            {
                AnnotationKind.Signature => AnnotationColors.Ink,
                AnnotationKind.FreehandHighlight => comments.Color,
                _ => AnnotationColors.Deep(comments.Color),
            };
            var width = kind switch
            {
                AnnotationKind.Signature => InkWidth,
                AnnotationKind.FreehandHighlight => AnnotationsViewModel.HighlighterWidth,
                _ => comments.LineWidth,
            };
            return comments.EditorForChange() is { } editor && comments.Added(page, editor.AddInk(page, points, strokeLengths, color, width, kind));
        }

        /// <summary>Adds a link over an area of a page.</summary>
        /// <param name="page">The page.</param>
        /// <param name="area">The area the link covers.</param>
        /// <param name="target">A web or mail address, or <c>page:</c> and a page number.</param>
        /// <returns><see langword="true"/> when added; <see langword="false"/> when the target is not an address or a page of the document.</returns>
        internal bool AddLink(int page, PageRect area, string target) =>
            comments.EditorForChange() is { } editor && comments.Added(page, editor.AddLink(page, area, target));

        /// <summary>
        /// Keeps a measurement on the page: its lines as a drawing whose comment is the measurement, and the measurement
        /// as text beside its last point, so it shows when the page is printed. Both are undone together.
        /// </summary>
        /// <param name="page">The page.</param>
        /// <param name="points">The measured points, in page space.</param>
        /// <param name="closed">Whether the shape closes back to its first point, as an area does.</param>
        /// <param name="description">The measurement, such as "Distance 12.4 m at 30°".</param>
        /// <returns><see langword="true"/> when it was added.</returns>
        internal bool AddMeasurement(int page, ReadOnlySpan<PagePoint> points, bool closed, string description)
        {
            if (comments.EditorForChange() is not { } editor || points.Length < 2)
            {
                return false;
            }

            PagePoint[] path = closed ? [.. points, points[0]] : [.. points];
            ReadOnlySpan<int> lengths = [path.Length];
            comments.BeginGroup();
            var line = editor.AddInk(page, path, lengths, AnnotationColors.Ink, InkWidth, AnnotationKind.Ink);
            var added = comments.Added(page, line);
            if (added)
            {
                _ = editor.SetContents(page, line, description);
                _ = comments.Added(page, editor.AddText(page, points[^1], description, MeasurementTextSize, AnnotationColors.Ink, AnnotationKind.TextBox));
            }

            comments.EndGroup();
            return added;
        }

        /// <summary>Asks for a note and adds it at a point.</summary>
        /// <param name="page">The page.</param>
        /// <param name="location">Where the note icon goes.</param>
        /// <returns>A cold signal that ends once the note is added or the question was given up.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal IObservable<RxVoid> AddNote(int page, PagePoint location) =>
            comments.Ask(
                new(
                    LocalizedMessage.Get(UiText, "Add Note"),
                    LocalizedMessage.Get(UiText, "Note"),
                    string.Empty,
                    LocalizedMessage.Get(UiText, "Add Note"),
                    true),
                text =>
                {
                    if (comments.EditorForChange() is { } editor)
                    {
                        _ = comments.Added(page, editor.AddNote(page, location, text, comments.Color));
                    }
                });

        /// <summary>Asks for text and writes it at a point, at the chosen size, in the deeper tone of the chosen colour.</summary>
        /// <param name="page">The page.</param>
        /// <param name="location">The top-left corner of the text.</param>
        /// <returns>A cold signal that ends once the text is added or the question was given up.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal IObservable<RxVoid> AddText(int page, PagePoint location) =>
            comments.Ask(
                new(
                    LocalizedMessage.Get(UiText, "Add Text"),
                    LocalizedMessage.Get(UiText, "Text to write on the page"),
                    string.Empty,
                    LocalizedMessage.Get(UiText, "Add Text"),
                    true),
                text =>
                {
                    if (comments.EditorForChange() is { } editor)
                    {
                        _ = comments.Added(page, editor.AddText(page, location, text, comments.FontSize, AnnotationColors.Deep(comments.Color), AnnotationKind.TextBox));
                    }
                });

        /// <summary>Asks for text and writes it as a callout pointing at a point.</summary>
        /// <param name="page">The page.</param>
        /// <param name="target">What the callout points at.</param>
        /// <param name="location">The top-left corner of the text.</param>
        /// <returns>A cold signal that ends once the callout is added or the question was given up.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal IObservable<RxVoid> AddCallout(int page, PagePoint target, PagePoint location) =>
            comments.Ask(
                new(
                    LocalizedMessage.Get(UiText, "Add Callout"),
                    LocalizedMessage.Get(UiText, "Text of the callout"),
                    string.Empty,
                    LocalizedMessage.Get(UiText, "Add Callout"),
                    true),
                text =>
                {
                    if (comments.EditorForChange() is { } editor)
                    {
                        _ = comments.Added(page, editor.AddCallout(page, target, location, text, comments.FontSize, AnnotationColors.Deep(comments.Color)));
                    }
                });

        /// <summary>Writes a signature or initials mark into its bounds as a removable signature annotation, then picks it.</summary>
        /// <param name="page">The page.</param>
        /// <param name="bounds">Where the mark goes, in page space.</param>
        /// <param name="mark">The mark.</param>
        /// <returns>The placed annotation, or <see langword="null"/> when it could not be placed.</returns>
        internal PageAnnotation? PlaceMark(int page, PageRect bounds, SignatureMark mark)
        {
            ArgumentNullException.ThrowIfNull(mark);
            var document = comments.DocumentForChange();
            if (document is null
                || DocumentFeature<IAnnotationEditor>.Get(document) is not { } editor
                || !mark.IsValid)
            {
                return null;
            }

            var imageSignatureEditor = DocumentFeature<IImageSignatureEditor>.Get(document);

            var index = mark.Style switch
            {
                SignatureMarkStyle.Typed => AddTypedMark(editor, page, bounds, mark),
                SignatureMarkStyle.Drawn => AddDrawnMark(editor, page, bounds, mark),
                SignatureMarkStyle.Image when imageSignatureEditor is IImageSignatureEditor images => images.AddImageSignature(page, bounds, mark.Pixels.Span, (int)mark.Width, (int)mark.Height),
                _ => -1,
            };
            if (!comments.Added(page, index))
            {
                return null;
            }

            comments.Selected = comments.Find(page, index);
            return comments.Selected;
        }
    }
}
