// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Geometry;

namespace HyperPdf.Core.Documents;

/// <summary>A tagged content region with a location on the current page.</summary>
/// <param name="TagId">The editable tag's object number.</param>
/// <param name="Bounds">The region in page space.</param>
[DebuggerDisplay("TagReadingRegion: tag {TagId}, {Bounds}")]
public readonly record struct TagReadingRegion(int TagId, PageRect Bounds);
