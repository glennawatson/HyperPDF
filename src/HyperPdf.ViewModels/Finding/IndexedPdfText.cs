// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.ViewModels.Finding;

/// <summary>Saved page text for one version of a local PDF.</summary>
/// <param name="Version">The index format.</param>
/// <param name="Length">The source file's length.</param>
/// <param name="ModifiedTicks">The source file's last modification time.</param>
/// <param name="Pages">The text in physical page order.</param>
[DebuggerDisplay("IndexedPdfText: {Length} bytes, {Pages.Length} pages")]
internal sealed record IndexedPdfText(int Version, long Length, long ModifiedTicks, string[] Pages);
