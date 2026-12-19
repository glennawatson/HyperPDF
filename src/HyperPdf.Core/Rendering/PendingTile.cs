// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Core.Rendering;

/// <summary>The latest request for a pending tile.</summary>
/// <param name="Latest">The most recent request.</param>
/// <param name="Started">Whether the render thread has taken it.</param>
/// <param name="Epoch">The invalidation epoch when the render started.</param>
/// <param name="Stamp">The queue stamp of the live entry for this tile; entries with another stamp are stale.</param>
internal readonly record struct PendingTile(RenderRequest Latest, bool Started, long Epoch, long Stamp);
