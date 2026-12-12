// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Runtime.InteropServices;
using HyperPresentation.Core.Rendering;
using HyperPresentation.Windowing.Rendering;

namespace HyperPdf.Viewer.Icons;

/// <summary>Writes icon coverage into a premultiplied render surface.</summary>
internal static class IconPixels
{
    /// <summary>The shift of the alpha channel in a colour.</summary>
    private const int AlphaShift = 24;

    /// <summary>The shift of the red channel.</summary>
    private const int RedShift = 16;

    /// <summary>The shift of the green channel.</summary>
    private const int GreenShift = 8;

    /// <summary>The largest value of a channel.</summary>
    private const uint ChannelMax = 255;

    /// <summary>Writes one piece of drawn coverage into a surface as premultiplied pixels of one colour.</summary>
    /// <param name="target">The surface pixels.</param>
    /// <param name="ink">The coverage and the colour.</param>
    /// <returns>Always <see langword="true"/>.</returns>
    internal static bool WriteInk(RenderTarget target, in IconInk ink)
    {
        var row = ArrayPool<byte>.Shared.Rent(target.Width);
        var alpha = ink.Color >> AlphaShift;
        var red = (ink.Color >> RedShift) & ChannelMax;
        var green = (ink.Color >> GreenShift) & ChannelMax;
        var blue = ink.Color & ChannelMax;
        for (var y = 0; y < target.Height; y++)
        {
            ink.Coverage.ReadRow(y, row);
            var pixels = MemoryMarshal.Cast<byte, uint>(target.Pixels.Slice(y * target.Stride, target.Width * sizeof(uint)));
            for (var x = 0; x < pixels.Length; x++)
            {
                var covered = (uint)PremultipliedColor.DivideBy255((int)(row[x] * alpha));
                pixels[x] = (covered << AlphaShift) | (Scale(red, covered) << RedShift) | (Scale(green, covered) << GreenShift) | Scale(blue, covered);
            }
        }

        ArrayPool<byte>.Shared.Return(row);
        return true;
    }

    /// <summary>Scales a channel by an alpha.</summary>
    /// <param name="channel">The channel, from 0 to 255.</param>
    /// <param name="alpha">The alpha, from 0 to 255.</param>
    /// <returns>The premultiplied channel.</returns>
    private static uint Scale(uint channel, uint alpha) => (uint)PremultipliedColor.DivideBy255((int)(channel * alpha));
}
