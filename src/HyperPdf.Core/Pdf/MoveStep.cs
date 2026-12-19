// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Geometry;

namespace HyperPdf.Engine;

/// <summary>The arguments of a move.</summary>
/// <param name="Name">The field.</param>
/// <param name="WidgetIndex">The widget.</param>
/// <param name="Bounds">The new rectangle.</param>
/// <param name="CancellationToken">Cancels the edit.</param>
internal readonly record struct MoveStep(string Name, int WidgetIndex, PageRect Bounds, CancellationToken CancellationToken);
