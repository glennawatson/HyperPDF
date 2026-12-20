// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdfLibrary.Document;

namespace HyperPdf.Engine;

/// <summary>A prepared source whose lifetime transfers when insertion commits.</summary>
/// <param name="Document">The source kept open for its imported objects.</param>
/// <param name="Pages">Its pages in insertion order.</param>
[DebuggerDisplay("ImportDocument: {Pages.Length} pages")]
internal sealed record ImportDocument(PdfDocument Document, int[] Pages);
