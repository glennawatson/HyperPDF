// Copyright (c) 2026 Glenn Watson. All rights reserved.
// Glenn Watson licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Search;

namespace HyperPdf.ViewModels.Finding;

/// <summary>The text and landmark matches for one page, in display order.</summary>
/// <param name="Index">The zero based page index.</param>
/// <param name="Text">The text matches with their highlights.</param>
/// <param name="Landmarks">The bookmark and note matches.</param>
internal readonly record struct FindPage(int Index, SearchHit[] Text, List<FindLandmark>? Landmarks);
