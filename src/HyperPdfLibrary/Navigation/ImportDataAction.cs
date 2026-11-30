// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdfLibrary.Navigation;

/// <summary>Imports form data (FDF) from a file.</summary>
/// <param name="File">The file, as written in the document, or null.</param>
[DebuggerDisplay("ImportDataAction: {File}")]
public sealed record ImportDataAction(string? File);
