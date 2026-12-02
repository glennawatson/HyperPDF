// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Layout;
using HyperPdf.Windowing.Rendering;

namespace HyperPdf.Viewer.Chrome;

/// <summary>Maps the scrollable document range onto one track beside the page area.</summary>
/// <param name="Track">The track in device pixels.</param>
/// <param name="Thumb">The portion of the track representing the current view.</param>
/// <param name="Range">The maximum scroll offset in canvas units.</param>
/// <param name="Vertical">Whether the track runs down the side of the pages.</param>
[DebuggerDisplay("PageScrollBar: {Track}")]
internal readonly record struct PageScrollBar(LayoutRect Track, LayoutRect Thumb, double Range, bool Vertical)
{
    /// <summary>Gets the position of the thumb along the track, in device pixels.</summary>
    internal double ThumbStart => Vertical ? Thumb.Y : Thumb.X;

    /// <summary>Gets the length of the track that the thumb can move through.</summary>
    private double Travel => Vertical ? Track.Height - Thumb.Height : Track.Width - Thumb.Width;

    /// <summary>Gets the geometry for an overflowing axis, or an empty track if all the pages fit on that axis.</summary>
    /// <param name="track">The available track.</param>
    /// <param name="viewport">The visible length in canvas units.</param>
    /// <param name="extent">The length of the document in canvas units.</param>
    /// <param name="offset">The current scroll offset.</param>
    /// <param name="vertical">Whether the track runs vertically.</param>
    /// <returns>The geometry.</returns>
    internal static PageScrollBar For(in LayoutRect track, double viewport, double extent, double offset, bool vertical)
    {
        var length = vertical ? track.Height : track.Width;
        var width = vertical ? track.Width : track.Height;
        var range = extent - viewport;
        if (range <= 0 || length <= 1 || width <= 0)
        {
            return default;
        }

        // A very long document still needs a thumb large enough to grab.
        var minimum = Math.Min(length - 1, width + width);
        var thumbLength = Math.Clamp(Math.Round(length * viewport / extent), minimum, length - 1);
        var start = (length - thumbLength) * Math.Clamp(offset / range, 0, 1);
        var thumb = vertical ? track with { Y = track.Y + start, Height = thumbLength } : track with { X = track.X + start, Width = thumbLength };
        return new(track, thumb, range, vertical);
    }

    /// <summary>Converts a dragged thumb position back to a document offset.</summary>
    /// <param name="start">The new top or left edge of the thumb, in device pixels.</param>
    /// <returns>The scroll offset in canvas units.</returns>
    internal double OffsetOf(double start) => Range * Math.Clamp((start - (Vertical ? Track.Y : Track.X)) / Travel, 0, 1);

    /// <summary>Draws the track and thumb above the page background.</summary>
    /// <param name="pass">The frame.</param>
    /// <param name="theme">The scrollbar colours.</param>
    internal void Draw(IFramePass pass, in ChromeTheme theme)
    {
        if (Range <= 0)
        {
            return;
        }

        pass.FillRect(Track, theme.ScrollTrack);
        pass.FillRect(Thumb, theme.ScrollThumb);
    }
}
