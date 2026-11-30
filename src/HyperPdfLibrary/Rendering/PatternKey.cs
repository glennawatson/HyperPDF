// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdfLibrary.Objects;

namespace HyperPdfLibrary.Rendering;

/// <summary>Identifies a recorded cell: the pattern, the colour of an uncoloured pattern, the resolution it was rasterised for and the optional content it was recorded under.</summary>
/// <param name="Pattern">The pattern's stream dictionary.</param>
/// <param name="Rgb">The colour of an uncoloured pattern, otherwise zero.</param>
/// <param name="ScaleBucket">The power of two at or above the page units one pattern unit spans.</param>
/// <param name="Mode">The layer version, layer zoom class and print mode the cell was recorded under.</param>
/// <param name="Oversample">How many pixels per device pixel the cell's period is rasterised at, chosen from the page's zoom band.</param>
[DebuggerDisplay("PatternKey: {Rgb:X6} scale 2^{ScaleBucket} oversample {Oversample}")]
internal readonly record struct PatternKey(PdfDictionary Pattern, uint Rgb, int ScaleBucket, RecordingMode Mode, int Oversample);
