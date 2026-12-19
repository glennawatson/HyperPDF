// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;

namespace HyperPdf.Core.Text.Layout;

/// <summary>The settings every line of one layout shares.</summary>
/// <param name="Format">The format.</param>
/// <param name="Ascent">The first baseline's depth below the top, in points.</param>
/// <param name="WrapWidth">The wrap width, or 0.</param>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct LineContext(TextFormat Format, float Ascent, float WrapWidth);
