// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Annotations;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Controls.Sheets;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>
/// The lists a tab's page marks are written to. The page view keeps the list it was given last, so two lists take turns and a
/// pointer that moves over the pages makes no new one.
/// </summary>
[DebuggerDisplay("PageMarkBuffers: {Settled.Count} settled, stale {IsStale}")]
internal sealed class PageMarkBuffers
{
    /// <summary>The list the view was given last.</summary>
    private List<SheetMark> _shown = [];

    /// <summary>The list written next.</summary>
    private List<SheetMark> _spare = [];

    /// <summary>Gets the marks that stay as they are while the pointer moves: search matches, guides, comment badges and the numbered tags.</summary>
    internal List<SheetMark> Settled { get; } = [];

    /// <summary>Gets room for a page's comments; it is overwritten.</summary>
    internal List<PageAnnotation> Annotations { get; } = [];

    /// <summary>Gets or sets a value indicating whether the settled marks must be made again.</summary>
    internal bool IsStale { get; set; } = true;

    /// <summary>Gets or sets the picture mark being placed, or <see langword="null"/> for none.</summary>
    internal SignatureMark? PictureOf { get; set; }

    /// <summary>Gets or sets the pixels of the picture mark being placed.</summary>
    internal ImagePixels? Picture { get; set; }

    /// <summary>Gets the list to write, emptied, which the view is given next.</summary>
    /// <returns>The list.</returns>
    internal List<SheetMark> Next()
    {
        var next = _spare;
        _spare = _shown;
        _shown = next;
        next.Clear();
        return next;
    }
}
