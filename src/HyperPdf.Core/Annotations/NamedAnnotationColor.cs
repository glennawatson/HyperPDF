// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Core.Annotations;

/// <summary>A comment colour a person can pick by name.</summary>
/// <param name="Name">The name.</param>
/// <param name="Color">The colour as 0xRRGGBB.</param>
[DebuggerDisplay("NamedAnnotationColor: {Name}, {Color}")]
public readonly record struct NamedAnnotationColor(string Name, uint Color);
