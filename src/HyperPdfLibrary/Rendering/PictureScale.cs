// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Numerics;

namespace HyperPdfLibrary.Rendering;

/// <summary>What a recorded picture depends on besides the page: the zoom band it serves and the layer zoom class.</summary>
/// <param name="UpperScale">The upper device scale of the zoom band, which picks image resolution.</param>
/// <param name="ZoomClass">The layer zoom class, which decides layers with zoom limits.</param>
[DebuggerDisplay("PictureScale: {UpperScale} class {ZoomClass}")]
internal readonly record struct PictureScale(float UpperScale, int ZoomClass)
{
    /// <summary>Gets the page-to-device matrix, without the tile offset, the picture is recorded for; null when it serves a zoom band.</summary>
    internal Matrix3x2? Device { get; init; }
}
