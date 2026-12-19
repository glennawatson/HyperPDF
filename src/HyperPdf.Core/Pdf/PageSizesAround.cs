// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Geometry;

namespace HyperPdf.Engine;

/// <summary>The page sizes before and after a page edit; published arrays are never written to, so they can be published again.</summary>
/// <param name="Before">The sizes before the edit, which its undo puts back.</param>
/// <param name="After">The sizes after it, which its redo puts back.</param>
[DebuggerDisplay("PageSizesAround: {Before.Length} to {After.Length} pages")]
internal sealed record PageSizesAround(PageSize[] Before, PageSize[] After);
