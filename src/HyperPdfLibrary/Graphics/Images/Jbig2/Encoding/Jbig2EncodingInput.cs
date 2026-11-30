// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdfLibrary.Graphics.Images.Jbig2.Encoding;

/// <summary>The page geometry and settings shared by candidate encodings.</summary>
/// <param name="Size">The page dimensions.</param>
/// <param name="Options">The caller's encoding settings.</param>
internal readonly record struct Jbig2EncodingInput(Jbig2Size Size, Jbig2EncodeOptions Options);
