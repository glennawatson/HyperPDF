// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>A reference line placed on a page.</summary>
/// <param name="Vertical">Whether the line marks a distance from the left edge.</param>
/// <param name="Points">The distance from the page edge in points.</param>
[DebuggerDisplay("PageGuide: {Points} pt, vertical {Vertical}")]
public readonly record struct PageGuide(bool Vertical, float Points);
