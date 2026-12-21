// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Core.Updates;

/// <summary>One file of a release, with what it must be once downloaded.</summary>
/// <param name="Name">Its file name.</param>
/// <param name="Address">Where it downloads from.</param>
/// <param name="Bytes">Its size.</param>
/// <param name="Sha256">Its SHA-256 as lower case hexadecimal, as the release publishes it.</param>
[DebuggerDisplay("UpdateAsset: {Name}, {Bytes} bytes")]
public sealed record UpdateAsset(string Name, Uri Address, long Bytes, string Sha256);
