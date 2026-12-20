// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Core.Text.Fonts;

/// <summary>Where the arrays of a font's segment map start in its subtable.</summary>
/// <param name="Starts">The start codes.</param>
/// <param name="Deltas">The glyph deltas.</param>
/// <param name="Ranges">The range offsets.</param>
[DebuggerDisplay("SegmentArrays: {Starts}, {Deltas}, {Ranges}")]
internal readonly record struct SegmentArrays(int Starts, int Deltas, int Ranges);
