// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Layout;
using HyperPdf.Windowing.Rendering;

namespace HyperPdf.Rendering.Cpu;

/// <summary>
/// Finds the part of the frame a new list of draws changes from the list the frame buffer was last drawn from. The draws the two
/// lists share at their start and at their end land in the same order on every pixel, so a pixel that none of the other draws
/// touches keeps the colour it has. Only the box round those other draws has to be drawn again.
/// </summary>
internal static class FrameChange
{
    /// <summary>The shift of the alpha byte of a colour.</summary>
    private const int AlphaShift = 24;

    /// <summary>The alpha of an opaque colour.</summary>
    private const uint Opaque = 255;

    /// <summary>The pixels a picture can reach past the pixels its place touches, because its edges are rounded to whole pixels.</summary>
    private const int RoundingRoom = 1;

    /// <summary>Finds the box of the frame whose pixels the new draws change.</summary>
    /// <param name="drawn">The draws the frame buffer holds the pixels of.</param>
    /// <param name="asked">The draws of the new frame.</param>
    /// <param name="width">The frame width.</param>
    /// <param name="height">The frame height.</param>
    /// <param name="changed">Receives the box, which is empty when no pixel changes.</param>
    /// <returns>
    /// <see langword="true"/> when drawing the box alone gives the new frame. A list that does not start with an opaque clear, fades
    /// a layer, or changes the clip or the clear between the frames has to be drawn whole.
    /// </returns>
    internal static bool TryFind(ReadOnlySpan<PassCommand> drawn, ReadOnlySpan<PassCommand> asked, int width, int height, out PixelClip changed)
    {
        changed = default;
        if (!CanLimit(drawn) || !CanLimit(asked) || HasGonePicture(asked))
        {
            return false;
        }

        var start = CommonPrefixLength(drawn, asked);
        var end = CommonSuffixLength(drawn[start..], asked[start..]);
        var box = new BlitRows(width, height, 0, 0);
        if (!TryGrow(drawn[start..^end], width, height, ref box) || !TryGrow(asked[start..^end], width, height, ref box))
        {
            return false;
        }

        changed = box.IsEmpty ? default : new(box.Left, box.Top, box.Right, box.Bottom);
        return true;
    }

    /// <summary>Tells whether a draw can change a pixel inside a box.</summary>
    /// <param name="command">The draw.</param>
    /// <param name="area">The box.</param>
    /// <param name="width">The frame width.</param>
    /// <param name="height">The frame height.</param>
    /// <returns><see langword="true"/> for a draw that lands in the box, and for any draw that changes how others land.</returns>
    internal static bool Reaches(in PassCommand command, in PixelClip area, int width, int height)
    {
        if (command.Kind is not (PassCommandKind.Fill or PassCommandKind.Picture))
        {
            return true;
        }

        var reach = Bounds(command, width, height);
        return reach.Left < area.Right && reach.Right > area.Left && reach.Top < area.Bottom && reach.Bottom > area.Top;
    }

    /// <summary>Gives the part of a clip that lies inside the changed box as well.</summary>
    /// <param name="clip">The clip.</param>
    /// <param name="changed">The changed box, or <see langword="null"/> when the whole frame is drawn.</param>
    /// <returns>The clip that both allow.</returns>
    internal static PixelClip Within(in PixelClip clip, PixelClip? changed)
    {
        if (changed is not { } box)
        {
            return clip;
        }

        var left = Math.Max(clip.Left, box.Left);
        var top = Math.Max(clip.Top, box.Top);
        return new(left, top, Math.Max(left, Math.Min(clip.Right, box.Right)), Math.Max(top, Math.Min(clip.Bottom, box.Bottom)));
    }

    /// <summary>Tells whether a list of draws leaves pixels that depend on its draws alone, one pixel at a time.</summary>
    /// <param name="commands">The draws.</param>
    /// <returns><see langword="true"/> when it starts with an opaque clear and fades no layer, which mixes the whole frame.</returns>
    private static bool CanLimit(ReadOnlySpan<PassCommand> commands)
    {
        if (commands.IsEmpty || commands[0].Kind != PassCommandKind.Clear || commands[0].Argb >> AlphaShift != Opaque)
        {
            return false;
        }

        foreach (ref readonly var command in commands)
        {
            if (command.Kind == PassCommandKind.SetOpacity)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Tells whether a list draws a picture whose pixels were let go, which draws nothing where the frame buffer still shows it.</summary>
    /// <param name="commands">The draws.</param>
    /// <returns><see langword="true"/> when it does.</returns>
    private static bool HasGonePicture(ReadOnlySpan<PassCommand> commands)
    {
        foreach (ref readonly var command in commands)
        {
            if (command.Surface is { IsGone: true })
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Counts the draws two lists share at their start. Each pair is compared with the draw's own equality, which the span
    /// helper would reach through a comparer it makes on first use.
    /// </summary>
    /// <param name="first">One list.</param>
    /// <param name="second">The other.</param>
    /// <returns>The number of draws.</returns>
    private static int CommonPrefixLength(ReadOnlySpan<PassCommand> first, ReadOnlySpan<PassCommand> second)
    {
        var most = Math.Min(first.Length, second.Length);
        var count = 0;
        while (count < most && first[count].Equals(second[count]))
        {
            count++;
        }

        return count;
    }

    /// <summary>Counts the draws two lists share at their end.</summary>
    /// <param name="first">One list.</param>
    /// <param name="second">The other.</param>
    /// <returns>The number of draws.</returns>
    private static int CommonSuffixLength(ReadOnlySpan<PassCommand> first, ReadOnlySpan<PassCommand> second)
    {
        var most = Math.Min(first.Length, second.Length);
        var count = 0;
        while (count < most && first[first.Length - count - 1].Equals(second[second.Length - count - 1]))
        {
            count++;
        }

        return count;
    }

    /// <summary>Grows a box to hold every pixel a run of draws can change.</summary>
    /// <param name="commands">The draws.</param>
    /// <param name="width">The frame width.</param>
    /// <param name="height">The frame height.</param>
    /// <param name="box">The box, grown in place.</param>
    /// <returns><see langword="false"/> when a draw clears the frame or changes the clip, so the frame has to be drawn whole.</returns>
    private static bool TryGrow(ReadOnlySpan<PassCommand> commands, int width, int height, ref BlitRows box)
    {
        foreach (ref readonly var command in commands)
        {
            switch (command.Kind)
            {
                case PassCommandKind.Fill or PassCommandKind.Picture:
                    {
                        var reach = Bounds(command, width, height);
                        if (!reach.IsEmpty)
                        {
                            box = new(Math.Min(box.Left, reach.Left), Math.Min(box.Top, reach.Top), Math.Max(box.Right, reach.Right), Math.Max(box.Bottom, reach.Bottom));
                        }

                        break;
                    }

                case PassCommandKind.BeginKept or PassCommandKind.EndKept:
                    {
                        // The start and end of a kept group draw nothing of their own.
                        break;
                    }

                default:
                    {
                        return false;
                    }
            }
        }

        return true;
    }

    /// <summary>Gets the pixels a fill or a picture can change, kept inside the frame.</summary>
    /// <param name="command">The draw.</param>
    /// <param name="width">The frame width.</param>
    /// <param name="height">The frame height.</param>
    /// <returns>The pixels.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static BlitRows Bounds(in PassCommand command, int width, int height)
    {
        var room = command.Kind == PassCommandKind.Picture ? RoundingRoom : 0;
        var area = command.Area;
        var reach = new LayoutRect(area.X - room, area.Y - room, area.Width + room + room, area.Height + room + room);
        var pixels = PixelClip.Of(reach, width, height);
        return new(pixels.Left, pixels.Top, pixels.Right, pixels.Bottom);
    }
}
