// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Viewer.Icons;

/// <summary>The filled outline and colour of a PDF action icon.</summary>
/// <param name="Coverage">The icon's pixel coverage.</param>
/// <param name="Color">The colour as ARGB.</param>
[DebuggerDisplay("IconInk: colour {Color}")]
internal readonly record struct IconInk(CoverageBuffer Coverage, uint Color);
