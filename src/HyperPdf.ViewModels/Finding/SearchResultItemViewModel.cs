// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Geometry;
using HyperPdf.Core.Search;

namespace HyperPdf.ViewModels.Finding;

/// <summary>A search hit listed in the sidebar.</summary>
/// <param name="Index">The position of the hit among all hits.</param>
/// <param name="PageIndex">The zero based page.</param>
/// <param name="Hit">The hit.</param>
/// <param name="Context">The text around the hit.</param>
[DebuggerDisplay("SearchResultItemViewModel: {PageIndex}: {Context}")]
public sealed record SearchResultItemViewModel(int Index, int PageIndex, SearchHit? Hit, string Context)
{
    /// <summary>Gets the destination of a bookmark or comment result.</summary>
    public PageRect? Location { get; init; }

    /// <summary>Gets whether the result comes from a bookmark.</summary>
    public bool IsBookmark { get; init; }

    /// <summary>Gets the place the result was found, in the selected interface language.</summary>
    public string Source => Hit is not null ? UiText.Get("Page text") : UiText.Get(IsBookmark ? "Bookmark" : "Comment");

    /// <summary>Gets the result's location and source as shown and spoken in the list.</summary>
    public string Caption => Hit is not null
        ? UiText.Format("Page {0}: {1}", PageNumber, Context)
        : UiText.Format("Page {0} · {1} · {2}", PageNumber, Source, Context);

    /// <summary>Gets the one based page number.</summary>
    public int PageNumber => PageIndex + 1;
}
