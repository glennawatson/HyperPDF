// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.ViewModels;

/// <summary>Asks for another viewer window on some documents.</summary>
/// <param name="Paths">The documents the new window opens, or none for an empty window.</param>
[DebuggerDisplay("NewWindowRequest: {Paths.Length} documents")]
public sealed record NewWindowRequest(string[] Paths);
