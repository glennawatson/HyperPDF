// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.ViewModels.Output;

/// <summary>What saving a copy found, and where the copy is.</summary>
/// <typeparam name="TReport">The kind of report.</typeparam>
/// <param name="Report">What the save found.</param>
/// <param name="Path">Where the copy was saved.</param>
[DebuggerDisplay("SavedCopyReport: {Report}, {Path}")]
internal readonly record struct SavedCopyReport<TReport>(TReport Report, string Path);
