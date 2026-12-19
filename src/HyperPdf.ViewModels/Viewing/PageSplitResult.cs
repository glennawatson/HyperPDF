// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.ViewModels.Viewing;

/// <summary>The output of splitting a PDF.</summary>
/// <param name="Written">The number of parts saved.</param>
/// <param name="Oversized">How many pages had to be saved over the limit.</param>
[System.Diagnostics.DebuggerDisplay("PageSplitResult: {Written} written, {Oversized} oversized")]
internal readonly record struct PageSplitResult(int Written, int Oversized);
