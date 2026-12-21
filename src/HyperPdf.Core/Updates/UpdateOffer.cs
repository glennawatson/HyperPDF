// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Core.Updates;

/// <summary>A newer release than the one running.</summary>
/// <param name="Version">Its version.</param>
/// <param name="Tag">Its tag, as the release names it.</param>
/// <param name="ReleasePage">The web page that describes it and lists its files.</param>
/// <param name="Asset">The file this copy of the viewer updates from, or <see langword="null"/> when its route downloads nothing or the release has no checked file for it.</param>
[DebuggerDisplay("UpdateOffer: {Tag}")]
public sealed record UpdateOffer(ReleaseVersion Version, string Tag, Uri ReleasePage, UpdateAsset? Asset);
