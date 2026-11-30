// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Core.Annotations;

/// <summary>The outcome of importing editable comments.</summary>
/// <param name="Applied">The comments and replies added or updated.</param>
/// <param name="Skipped">The comments and replies left out.</param>
/// <param name="Problem">Why the file was refused, if any.</param>
[DebuggerDisplay("CommentDataImportResult: {Applied} applied, {Skipped} skipped, {Problem}")]
public readonly record struct CommentDataImportResult(int Applied, int Skipped, string? Problem);
