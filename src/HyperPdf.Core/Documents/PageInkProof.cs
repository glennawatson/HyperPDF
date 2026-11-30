// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Core.Documents;

/// <summary>A page's ink plate or combined ink coverage.</summary>
/// <param name="Image">The preview.</param>
/// <param name="Peak">The greatest combined ink percentage, when showing coverage.</param>
/// <param name="AreaOverLimit">The percentage of the page above the chosen limit.</param>
[DebuggerDisplay("PageInkProof: peak {Peak}%, over limit {AreaOverLimit}%")]
public readonly record struct PageInkProof(PageImageSource Image, int Peak, double AreaOverLimit);
