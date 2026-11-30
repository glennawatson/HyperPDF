// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdfLibrary.Objects;

namespace HyperPdfLibrary.Filters;

/// <summary>Where a filter chain's data came from: the open context for cancellation and diagnostics, and the stream's object number.</summary>
/// <param name="Context">The open context, or <see langword="null"/>.</param>
/// <param name="ObjectNumber">The stream's object number, or 0.</param>
/// <param name="CancellationToken">Cancels this decode operation.</param>
internal readonly record struct DecodeSource(PdfOpenContext? Context, int ObjectNumber, CancellationToken CancellationToken);
