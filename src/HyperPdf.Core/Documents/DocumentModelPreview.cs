// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Core.Documents;

/// <summary>A rendered still-frame preview and plain-language description of an embedded 3D model annotation.</summary>
/// <param name="Width">The rendered frame width in pixels, or 0 when no frame could be rendered.</param>
/// <param name="Height">The rendered frame height in pixels, or 0 when no frame could be rendered.</param>
/// <param name="BgraPixels">The rendered BGRA pixels, or empty when no frame could be rendered.</param>
/// <param name="Description">A plain-language summary of what the model holds.</param>
/// <param name="ActivationNote">A note when the document requested automatic activation, or <see langword="null"/>.</param>
[DebuggerDisplay("DocumentModelPreview: {Width}x{Height} {Description}")]
public sealed record DocumentModelPreview(int Width, int Height, byte[] BgraPixels, string Description, string? ActivationNote);
