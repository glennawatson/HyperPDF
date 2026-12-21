// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Core.Updates;

/// <summary>The semantic version of a release, such as <c>1.4.0</c> or <c>2.0.0-beta.1</c>. <see cref="ReleaseVersions"/> reads and orders them.</summary>
/// <param name="Major">The major number.</param>
/// <param name="Minor">The minor number.</param>
/// <param name="Patch">The patch number.</param>
/// <param name="PreRelease">The pre-release identifiers after the dash, such as <c>beta.1</c>; empty for a full release.</param>
[DebuggerDisplay("ReleaseVersion: {Major}.{Minor}.{Patch} {PreRelease}")]
public readonly record struct ReleaseVersion(int Major, int Minor, int Patch, string PreRelease);
