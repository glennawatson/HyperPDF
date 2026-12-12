// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Rendering;
using HyperPresentation.Core.Layout;

namespace HyperPdf.Presentation.Canvas;

/// <summary>What one frame of the page canvas is drawn from.</summary>
/// <param name="Tab">The tab shown.</param>
/// <param name="Document">The document.</param>
/// <param name="Hub">The render hub holding the tile cache and the scheduler.</param>
/// <param name="Viewport">The part of the canvas in view.</param>
/// <param name="RenderScaling">Device pixels per canvas unit.</param>
/// <param name="Generation">The render generation for requests made this frame.</param>
[DebuggerDisplay("FrameContext: generation {Generation}")]
public readonly record struct FrameContext(DocumentTabViewModel Tab, IDocument Document, RenderHub Hub, LayoutRect Viewport, double RenderScaling, int Generation)
{
    /// <summary>Queues a render request for the tab's canvas.</summary>
    /// <param name="key">The tile key.</param>
    /// <param name="info">What to render.</param>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <param name="priority">The priority.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Request(in TileKey key, in PageRenderInfo info, int width, int height, RenderPriority priority) =>
        Hub.Scheduler.Request(new(key, Document, info, width, height, priority, Tab.CanvasClient, Generation, Tab.PageTone) { CancellationToken = Tab.SelectedWorkToken });
}
