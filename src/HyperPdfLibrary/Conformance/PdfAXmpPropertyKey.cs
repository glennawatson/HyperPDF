// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdfLibrary.Conformance;

/// <summary>Names an XMP property by namespace and local name.</summary>
/// <param name="Namespace">The namespace URI.</param>
/// <param name="Name">The local name.</param>
internal readonly record struct PdfAXmpPropertyKey(string? Namespace, string Name);
