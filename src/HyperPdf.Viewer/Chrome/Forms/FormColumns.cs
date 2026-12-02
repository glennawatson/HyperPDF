// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Viewer.Chrome.Forms;

/// <summary>The widths of a form dialog's two columns, in device pixels.</summary>
/// <param name="Rows">The width of the column of rows.</param>
/// <param name="Picture">The width of the picture's column, or 0 for a dialog without one.</param>
internal readonly record struct FormColumns(int Rows, int Picture);
