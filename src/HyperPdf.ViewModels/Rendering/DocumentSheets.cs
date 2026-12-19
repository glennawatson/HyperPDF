// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPresentation.Controls.Sheets;
using HyperPresentation.Core.Rendering;

namespace HyperPdf.ViewModels.Rendering;

/// <summary>Gives a document's pages to a sheet view as sheets in points, rendered by the document's own renderer.</summary>
/// <param name="document">The open document.</param>
/// <param name="id">The number that keeps this view's tiles apart from other views' in the shared cache.</param>
[DebuggerDisplay("DocumentSheets: {SheetCount} pages")]
public sealed class DocumentSheets(IDocument document, int id) : ISheetSource
{
    /// <inheritdoc/>
    public int Id => id;

    /// <inheritdoc/>
    public int SheetCount => document.PageCount;

    /// <inheritdoc/>
    public bool IsDisposed => document.IsDisposed;

    /// <inheritdoc/>
    public SheetSize SizeOf(int sheet)
    {
        var size = document.GetPageSize(sheet);
        return new(size.Width, size.Height);
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool PrepareAhead(in SheetRender render, CancellationToken cancellationToken) => document.PrepareAhead(InfoOf(render), cancellationToken);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Render(in SheetRender render, RenderTarget target) => document.Render(InfoOf(render), target);

    /// <summary>Turns a sheet render into the document's page render.</summary>
    /// <param name="render">The sheet render.</param>
    /// <returns>The page render, turned as the view shows it, with its comments and form fields.</returns>
    private static PageRenderInfo InfoOf(in SheetRender render) =>
        new(render.Sheet, render.Scale, (PageRotation)render.Rotation, render.OffsetX, render.OffsetY, RenderFlags.Annotations);
}
