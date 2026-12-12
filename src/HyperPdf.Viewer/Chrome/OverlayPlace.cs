// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Viewer.Text;
using HyperPresentation.Core.Layout;
using HyperPresentation.Windowing.Rendering;

namespace HyperPdf.Viewer.Chrome;

/// <summary>What a menu, a dialog or the search bar is laid out with.</summary>
/// <param name="Look">The window's control style.</param>
/// <param name="Size">The window size in device pixels.</param>
/// <param name="Area">The part of the window left for the pages, in device pixels. Its top is the bottom of the bars.</param>
[DebuggerDisplay("OverlayPlace {Size} area {Area}")]
internal readonly record struct OverlayPlace(ChromeLook Look, SurfaceSize Size, LayoutRect Area)
{
    /// <summary>Gets the text measurer.</summary>
    internal TextRuns Runs => Look.Runs;

    /// <summary>Gets the scaled layout sizes.</summary>
    internal ChromeMetrics Metrics => Look.Metrics;
}
