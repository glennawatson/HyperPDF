// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.ViewModels.Viewing;

/// <summary>The limit for each PDF part.</summary>
/// <param name="Limit">The page count or size in mebibytes.</param>
/// <param name="BySize">Whether the limit is a file size.</param>
[System.Diagnostics.DebuggerDisplay("PageSplitRule: {Limit}, by size {BySize}")]
internal readonly record struct PageSplitRule(int Limit, bool BySize);
