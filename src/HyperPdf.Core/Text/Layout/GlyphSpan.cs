// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Core.Text.Layout;

/// <summary>The glyphs of a line.</summary>
/// <param name="Start">The first glyph.</param>
/// <param name="End">The glyph after the last.</param>
[DebuggerDisplay("GlyphSpan: {Start}, {End}")]
internal readonly record struct GlyphSpan(int Start, int End);
