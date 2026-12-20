// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace HyperPdf.ViewModels.Preferences;

/// <summary>Turns the settings' 0xRRGGBB colours into the 0xAARRGGBB ones a colour picker shows, and back.</summary>
internal static class PreferenceColours
{
    /// <summary>The alpha of a solid colour.</summary>
    private const uint Solid = 0xFF000000U;

    /// <summary>Makes a saved colour solid.</summary>
    /// <param name="rgb">The colour as 0xRRGGBB.</param>
    /// <returns>The colour as 0xAARRGGBB.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static uint ToArgb(uint rgb) => rgb | Solid;

    /// <summary>Drops a picked colour's alpha.</summary>
    /// <param name="argb">The colour as 0xAARRGGBB.</param>
    /// <returns>The colour as 0xRRGGBB.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static uint ToRgb(uint argb) => argb & ~Solid;
}
