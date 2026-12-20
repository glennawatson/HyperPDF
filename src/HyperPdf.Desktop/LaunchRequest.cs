// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Desktop;

/// <summary>What a second launch asks of the viewer that is already running.</summary>
/// <param name="ActivationToken">What lets the running window come to the front, or empty when the system needs nothing.</param>
/// <param name="Paths">The files or addresses to open; none when the launch only asks for the window.</param>
[DebuggerDisplay("LaunchRequest: {Paths.Count} files")]
public sealed record LaunchRequest(string ActivationToken, IReadOnlyList<string> Paths);
