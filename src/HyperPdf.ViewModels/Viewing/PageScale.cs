// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.Core.Annotations;
using HyperPresentation.Core.Input;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Turns sizes on screen into page units and back, and an arrow key into a small move.</summary>
internal static class PageScale
{
    /// <summary>The pixels of a point at full zoom, before the display's own scale.</summary>
    private const double PixelsPerPoint = 96.0 / 72.0;

    /// <summary>How near a grip or a corner a press still counts as on it, in pixels.</summary>
    private const double ReachPixels = 8;

    /// <summary>Gets the pixels a page unit takes on screen, at a display scale of one.</summary>
    /// <param name="tab">The tab.</param>
    /// <returns>The scale.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static double Of(DocumentTabViewModel tab) => tab.Zoom * PixelsPerPoint;

    /// <summary>Gets how near a grip or a corner a press still counts as on it, in page units: the same on screen at any zoom.</summary>
    /// <param name="tab">The tab.</param>
    /// <returns>The reach.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static float ReachOf(DocumentTabViewModel tab) => (float)(ReachPixels / Of(tab));

    /// <summary>Gets the move an arrow key makes of what is picked or placed: a fine one with Shift, and none for any other key or modifier.</summary>
    /// <param name="key">The key.</param>
    /// <param name="held">The modifiers held.</param>
    /// <returns>The move in page units, across and down.</returns>
    internal static Core.Geometry.PagePoint StepOf(Key key, KeyModifiers held)
    {
        if ((held & ~KeyModifiers.Shift) != 0)
        {
            return default;
        }

        var step = held == KeyModifiers.Shift ? SignatureMarkLayout.FineMoveStep : SignatureMarkLayout.MoveStep;
        return key switch
        {
            Key.Left => new(-step, 0),
            Key.Right => new(step, 0),
            Key.Up => new(0, -step),
            Key.Down => new(0, step),
            _ => default,
        };
    }
}
