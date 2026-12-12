// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPresentation.Controls.Elements;
using HyperPresentation.Core.Layout;
using HyperPresentation.Windowing.Rendering;

namespace HyperPdf.Viewer.Icons;

/// <summary>Draws a PDF command's artwork in a HyperPresentation tool button.</summary>
/// <param name="Runs">The window's icon cache.</param>
/// <param name="Icon">The artwork to paint.</param>
internal sealed record PdfToolIcon(IconRuns Runs, ChromeIcon Icon) : IToolIcon
{
    /// <inheritdoc/>
    public void Paint(IFramePass pass, in LayoutRect bounds, uint foreground)
    {
        if (Runs.Get(Icon, (int)bounds.Width, foreground) is { } surface)
        {
            pass.DrawSurface(surface, bounds, false);
        }
    }
}
