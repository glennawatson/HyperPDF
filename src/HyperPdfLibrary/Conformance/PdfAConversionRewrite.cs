// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdfLibrary.Objects;

namespace HyperPdfLibrary.Conformance;

/// <summary>One run of <see cref="PdfAConversionRewriter"/>: the fix and its state.</summary>
/// <typeparam name="TState">The fix's state.</typeparam>
/// <param name="State">The state passed to the fix.</param>
/// <param name="Fix">Returns a changed copy of a dictionary, or <see langword="null"/> to leave it.</param>
[DebuggerDisplay("PdfAConversionRewrite: {State}")]
internal sealed record PdfAConversionRewrite<TState>(TState State, Func<TState, PdfDictionary, PdfDictionary?> Fix);
