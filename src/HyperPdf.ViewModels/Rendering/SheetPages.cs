// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPresentation.Controls.Sheets;

namespace HyperPdf.ViewModels.Rendering;

/// <summary>Describes a page for the page view.</summary>
internal static class SheetPages
{
    /// <summary>Turns a sheet render into the document's page render.</summary>
    /// <param name="render">The sheet render.</param>
    /// <returns>The page render, turned as the view shows it, with its comments and form fields.</returns>
    internal static PageRenderInfo InfoOf(in SheetRender render) =>
        new(render.Sheet, render.Scale, (PageRotation)render.Rotation, render.OffsetX, render.OffsetY, RenderFlags.Annotations);
}
