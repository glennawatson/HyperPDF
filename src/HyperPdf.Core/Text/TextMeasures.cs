// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Core.Text;

/// <summary>The sizes of a text format.</summary>
/// <param name="Size">The text size, in points.</param>
/// <param name="Line">The line spacing, in lines.</param>
/// <param name="Spacing">The extra space after each character, in points.</param>
[DebuggerDisplay("TextMeasures: {Size}, {Line}, {Spacing}")]
internal readonly record struct TextMeasures(float Size, float Line, float Spacing);
