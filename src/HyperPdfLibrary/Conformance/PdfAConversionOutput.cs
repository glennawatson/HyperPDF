// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdfLibrary.Conformance;

/// <summary>The outcome of a conversion and the converted file.</summary>
/// <param name="Result">The outcome.</param>
/// <param name="File">The file, or <see langword="null"/> when the conversion stopped.</param>
[DebuggerDisplay("PdfAConversionOutput: {Result}")]
internal sealed record PdfAConversionOutput(PdfAConversionResult Result, byte[]? File);
