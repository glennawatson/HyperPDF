// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Core.Text.Fonts;

/// <summary>A table of a font file.</summary>
/// <param name="Tag">The table's tag.</param>
/// <param name="Offset">Where it starts in the file.</param>
/// <param name="Length">Its length in bytes.</param>
[DebuggerDisplay("SfntTable: {Tag}, {Offset}, {Length}")]
internal readonly record struct SfntTable(uint Tag, int Offset, int Length);
