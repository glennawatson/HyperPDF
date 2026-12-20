// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Platform.Windows.Printing;

/// <summary>A printer's resolution and printable area.</summary>
/// <param name="DpiX">The horizontal resolution.</param>
/// <param name="DpiY">The vertical resolution.</param>
/// <param name="Width">The printable width in pixels.</param>
/// <param name="Height">The printable height in pixels.</param>
internal readonly record struct PrinterDevice(int DpiX, int DpiY, int Width, int Height);
