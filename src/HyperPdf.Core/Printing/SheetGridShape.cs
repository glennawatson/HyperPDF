// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Core.Printing;

/// <summary>How pages are set out on a sheet of paper.</summary>
/// <param name="Columns">The columns.</param>
/// <param name="Rows">The rows.</param>
/// <param name="Landscape">Whether the sheet is sideways.</param>
[DebuggerDisplay("SheetGridShape: {Columns}, {Rows}, {Landscape}")]
public readonly record struct SheetGridShape(int Columns, int Rows, bool Landscape);
