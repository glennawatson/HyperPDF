// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Core.Text.Fonts;

/// <summary>Where a font face is.</summary>
/// <param name="Path">The file.</param>
/// <param name="FaceIndex">The face's place in a file that holds several.</param>
[DebuggerDisplay("FontLocation: {Path}, {FaceIndex}")]
internal readonly record struct FontLocation(string Path, int FaceIndex);
