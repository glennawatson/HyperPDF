// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.InteropServices;

namespace HyperPdf.Core.Updates;

/// <summary>This copy of the viewer, as an update sees it.</summary>
/// <param name="Kind">How it was installed.</param>
/// <param name="Route">How a new version reaches it.</param>
/// <param name="Architecture">The processor it runs on, which picks the file to download.</param>
/// <param name="ReplacedPath">The AppImage file or app bundle a new version takes the place of, or empty when the route replaces nothing.</param>
[DebuggerDisplay("UpdateTarget: {Kind} by {Route}")]
public sealed record UpdateTarget(InstallKind Kind, UpdateRoute Route, Architecture Architecture, string ReplacedPath);
