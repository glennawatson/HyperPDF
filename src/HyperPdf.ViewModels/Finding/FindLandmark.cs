// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Geometry;

namespace HyperPdf.ViewModels.Finding;

/// <summary>A search match outside the page text, with an optional point or area to go to.</summary>
/// <param name="Context">The words that matched.</param>
/// <param name="Location">The destination within the page.</param>
/// <param name="IsBookmark">Whether the result comes from the bookmark tree.</param>
internal readonly record struct FindLandmark(string Context, PageRect? Location, bool IsBookmark);
