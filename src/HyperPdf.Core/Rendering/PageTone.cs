// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Core.Rendering;

/// <summary>The colours pages are shown in: white paper becomes the paper colour, black ink the ink colour, and every shade between them follows.</summary>
/// <param name="Paper">The paper colour as 0xRRGGBB.</param>
/// <param name="Ink">The ink colour as 0xRRGGBB.</param>
[DebuggerDisplay("PageTone: Paper {Paper} Ink {Ink}")]
public sealed record PageTone(uint Paper, uint Ink)
{
    /// <summary>White paper.</summary>
    private const uint White = 0xFFFFFFU;

    /// <summary>Gets the tone that shows pages as they are.</summary>
    public static PageTone None { get; } = new(White, 0);

    /// <summary>Gets a value indicating whether pages are shown as they are.</summary>
    public bool IsIdentity => Paper == White && Ink == 0;
}
