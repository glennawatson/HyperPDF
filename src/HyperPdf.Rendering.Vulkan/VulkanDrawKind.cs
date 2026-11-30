// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Rendering.Vulkan;

/// <summary>The kinds of drawing a frame records.</summary>
internal enum VulkanDrawKind
{
    /// <summary>Clears the whole frame to a colour.</summary>
    Clear = 0,

    /// <summary>Fills a rectangle with a colour.</summary>
    Fill = 1,

    /// <summary>Draws a tile.</summary>
    Tile = 2,

    /// <summary>Limits what is drawn after it to a rectangle of the frame.</summary>
    Clip = 3,

    /// <summary>Lets what is drawn after it reach the whole frame again.</summary>
    Unclip = 4,
}
