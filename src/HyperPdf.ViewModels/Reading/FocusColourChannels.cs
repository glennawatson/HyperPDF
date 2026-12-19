// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.ViewModels.Reading;

/// <summary>Works with the channels of a colour.</summary>
internal static class FocusColourChannels
{
    /// <summary>The mask of one colour channel.</summary>
    private const uint ChannelMask = 0xFF;

    /// <summary>Reads one channel of a packed colour.</summary>
    /// <param name="rgb">The colour as 0xRRGGBB.</param>
    /// <param name="shift">Where the channel starts, in bits.</param>
    /// <returns>The channel, 0 to 255.</returns>
    internal static uint Channel(uint rgb, int shift) => (rgb >> shift) & ChannelMask;
}
