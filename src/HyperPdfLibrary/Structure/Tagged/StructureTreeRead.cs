// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdfLibrary.Structure.Tagged;

/// <summary>The result of reading a document's structure tree once, kept in the document's state.</summary>
/// <param name="Tree">The tree, or <see langword="null"/> when the document has none.</param>
internal sealed record StructureTreeRead(PdfStructureTree? Tree);
