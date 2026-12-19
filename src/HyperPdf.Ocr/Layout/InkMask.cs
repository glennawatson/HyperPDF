// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Ocr.Layout;

/// <summary>A page reduced to ink and paper: one byte for each pixel, 1 where there is ink.</summary>
[DebuggerDisplay("InkMask: {Width} by {Height}")]
public sealed class InkMask
{
    /// <summary>The number of grey levels.</summary>
    internal const int Levels = 256;

    /// <summary>The ink byte.</summary>
    internal const byte Ink = 1;

    /// <summary>The pixels, row after row, 1 for ink. The array is kept between pages and may be longer than the page.</summary>
    private byte[] _pixels = [];

    /// <summary>Initializes a new instance of the <see cref="InkMask"/> class, empty.</summary>
    internal InkMask()
    {
    }

    /// <summary>Gets a value indicating whether the ink is darker than the paper, which is how a page is usually printed.</summary>
    public bool InkIsDark { get; private set; }

    /// <summary>Gets the width in pixels.</summary>
    public int Width { get; private set; }

    /// <summary>Gets the height in pixels.</summary>
    public int Height { get; private set; }

    /// <summary>Gets the pixels, row after row, 1 for ink.</summary>
    public ReadOnlySpan<byte> Pixels => _pixels.AsSpan(0, Width * Height);

    /// <summary>
    /// Separates ink from paper. The level between the two is the one that best splits the page's grey levels in two,
    /// and the side with fewer pixels is the ink, so light text on a dark page works as well as dark text on a light one.
    /// The mask is the scratch memory's own, so it is valid until the next page is built.
    /// </summary>
    /// <param name="grey">The pixels of the page, one byte each.</param>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <param name="scratch">The working memory that owns the mask.</param>
    /// <returns>The mask.</returns>
    public static InkMask Build(ReadOnlySpan<byte> grey, int width, int height, RecognitionScratch scratch)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        ArgumentOutOfRangeException.ThrowIfLessThan(grey.Length, width * height);
        ArgumentNullException.ThrowIfNull(scratch);
        Span<int> histogram = stackalloc int[Levels];
        var count = width * height;
        InkLevels.Count(grey[..count], histogram);
        var threshold = InkLevels.OtsuLevel(histogram, count);
        var dark = 0;
        for (var level = 0; level <= threshold; level++)
        {
            dark += histogram[level];
        }

        var mask = scratch.Ink;
        mask.Fill(grey[..count], width, height, (byte)threshold, dark <= count - dark);
        return mask;
    }

    /// <summary>Finds the box around the ink in an area.</summary>
    /// <param name="area">The area to search, in pixels; the parts outside the page are ignored.</param>
    /// <param name="extent">Receives the box around the ink.</param>
    /// <returns><see langword="true"/> when the area has any ink.</returns>
    public bool TryGetExtent(TextLine area, out TextLine extent)
    {
        var left = Math.Max(0, area.Left);
        var right = Math.Min(Width - 1, area.Right);
        var top = Math.Max(0, area.Top);
        var bottom = Math.Min(Height - 1, area.Bottom);
        var found = new TextLine(int.MaxValue, int.MaxValue, int.MinValue, int.MinValue);
        for (var y = top; y <= bottom; y++)
        {
            var row = _pixels.AsSpan((y * Width) + left, Math.Max(0, right - left + 1));
            var first = row.IndexOf(Ink);
            if (first < 0)
            {
                continue;
            }

            found = new(
                Math.Min(found.Left, left + first),
                Math.Min(found.Top, y),
                Math.Max(found.Right, left + row.LastIndexOf(Ink)),
                y);
        }

        extent = found;
        return found.Left != int.MaxValue;
    }

    /// <summary>Marks the pixels of a page as ink or paper.</summary>
    /// <param name="grey">The pixels of the page.</param>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <param name="threshold">The highest level of the darker side.</param>
    /// <param name="darkIsInk">Whether the darker side is the ink.</param>
    internal void Fill(ReadOnlySpan<byte> grey, int width, int height, byte threshold, bool darkIsInk)
    {
        if (_pixels.Length < grey.Length)
        {
            _pixels = new byte[grey.Length];
        }

        Width = width;
        Height = height;
        InkIsDark = darkIsInk;
        InkLevels.Threshold(grey, _pixels, threshold, darkIsInk);
    }
}
