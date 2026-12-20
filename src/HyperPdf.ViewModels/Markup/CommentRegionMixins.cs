// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPdf.Core.Text;
using HyperPdf.Engine;
using HyperPdfLibrary.Drawing;
using HyperPdfLibrary.Forms.Detection;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Finds the blank places on a page where text can be typed.</summary>
internal static class CommentRegionMixins
{
    /// <summary>The padding on both sides of a box's text, in points.</summary>
    private const float BothPaddings = AnnotationsViewModel.BoxPadding * 2;

    /// <summary>How far above a line text sits, as a share of the text size, so letters rest on it.</summary>
    private const float AboveLine = 0.15F;

    /// <summary>The share of a box's height its text may take.</summary>
    private const float BoxFill = 0.8F;

    /// <summary>The share of a comb box's width a character may take, as a text size.</summary>
    private const float CellFill = 1.1F;

    /// <summary>Finds the blank places on a page where text can be typed.</summary>
    /// <param name="comments">The comments of the open document.</param>
    extension(AnnotationsViewModel comments)
    {
        /// <summary>
        /// Gets the places to write found on a page, starting to read the page when it has not been read. Forms with
        /// fillable fields are filled through their fields, so they are not read.
        /// </summary>
        /// <param name="page">The page.</param>
        /// <returns>The places, or an empty list while the page is being read.</returns>
        internal PdfFormRegion[] RegionsOn(int page)
        {
            if (comments.Owner.TryGetDocument() is not { } document || comments.Owner.Forms.HasForm)
            {
                return [];
            }

            if (!ReferenceEquals(document, comments.RegionsDocument))
            {
                comments.Regions.Clear();
                comments.ReadingRegions.Clear();
                comments.RegionsDocument = document;
            }

            if (comments.Regions.TryGetValue(page, out var found))
            {
                return found;
            }

            if (comments.ReadingRegions.Add(page))
            {
                comments.Subscriptions.Add(comments.ReadRegions(document, page).SubscribeSafe(static _ => { }, ErrorTrace.Write));
            }

            return [];
        }

        /// <summary>Finds the place to write under a point.</summary>
        /// <param name="page">The page.</param>
        /// <param name="point">The point.</param>
        /// <returns>The place, or <see langword="null"/>.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal PdfFormRegion? RegionAt(int page, PagePoint point) => PdfFormRegion.At(comments.RegionsOn(page), new(point.X, point.Y));

        /// <summary>Starts typing fitted to a place to write: the text size fits it, and a comb takes one character per box.</summary>
        /// <param name="page">The page.</param>
        /// <param name="region">The place.</param>
        /// <returns><see langword="true"/> when typing started.</returns>
        internal bool BeginInRegion(int page, PdfFormRegion region)
        {
            var bounds = region.Bounds;
            var fit = region.Kind switch
            {
                PdfFormRegionKind.Comb => Math.Min(bounds.Height * BoxFill / comments.LineSpacing, bounds.Width / region.Cells * CellFill),
                PdfFormRegionKind.Box => (bounds.Height - BothPaddings) / comments.LineSpacing,
                _ => bounds.Height / comments.LineSpacing,
            };
            var size = Math.Clamp(Math.Min(comments.FontSize, fit), TextFormat.MinFontSize, TextFormat.MaxFontSize);
            var lineHeight = size * comments.LineSpacing;
            comments.LoadingFormat = true;
            try
            {
                comments.FontSize = size;
                comments.CombCells = region.Kind == PdfFormRegionKind.Comb ? region.Cells : 0;
            }
            finally
            {
                comments.LoadingFormat = false;
            }

            return region.Kind switch
            {
                PdfFormRegionKind.Comb => comments.BeginTextAt(page, new(bounds.Left, bounds.Top + ((bounds.Height - lineHeight) * AnnotationsViewModel.Half)), bounds.Width),
                PdfFormRegionKind.Box => comments.BeginTextAt(
                    page,
                    new(bounds.Left + AnnotationsViewModel.BoxPadding, bounds.Top + ((bounds.Height - lineHeight) * AnnotationsViewModel.Half)),
                    bounds.Width - BothPaddings),
                _ => comments.BeginTextAt(page, new(bounds.Left, bounds.Bottom - lineHeight - (size * AboveLine)), bounds.Width),
            };
        }

        /// <summary>Reads a page's places to write off the UI thread, then offers them.</summary>
        /// <param name="document">The document.</param>
        /// <param name="page">The page.</param>
        /// <returns>A cold signal that ends once the page's places are offered.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private IObservable<RxVoid> ReadRegions(IDocument document, int page) =>
            document.PreparePage(page)
                .SwitchMap(_ => Signal.Start(() => comments.FindRegions(document, page), TaskPoolSequencer.Default))
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Select(found => comments.RegionsRead(document, page, found));

        /// <summary>Finds the places to write on a page; the read runs once per page, off the UI thread.</summary>
        /// <param name="document">The document.</param>
        /// <param name="page">The page.</param>
        /// <returns>The places.</returns>
        private PdfFormRegion[] FindRegions(IDocument document, int page)
        {
            var output = new List<PdfFormRegion>();
            if (document is HyperPdfDocument { Library: { } library })
            {
                comments.Finder.Find(library, page, output, comments.Owner.LifetimeToken);
            }

            return output.ToArray();
        }

        /// <summary>Keeps a page's places, unless the document changed meanwhile.</summary>
        /// <param name="document">The document the places were read from.</param>
        /// <param name="page">The page.</param>
        /// <param name="found">The places.</param>
        /// <returns>The completion value.</returns>
        private RxVoid RegionsRead(IDocument document, int page, PdfFormRegion[] found)
        {
            if (ReferenceEquals(document, comments.RegionsDocument))
            {
                comments.Regions[page] = found;
                comments.RegionsVersion++;
            }

            return RxVoid.Default;
        }
    }
}
