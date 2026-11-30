// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdfLibrary.Optimizing;

/// <summary>Something an optimisation run left alone, and why.</summary>
/// <param name="Category">The kind of optimisation that was skipped.</param>
/// <param name="ObjectNumber">The source object, or zero for the whole document.</param>
/// <param name="Reason">Why it was left alone, in plain words.</param>
[DebuggerDisplay("PdfOptimizeSkip: {Category} {ObjectNumber} {Reason}")]
public readonly record struct PdfOptimizeSkip(PdfOptimizeCategory Category, int ObjectNumber, string Reason);
