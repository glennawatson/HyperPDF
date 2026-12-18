// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Core.Documents;

/// <summary>A document information property that differs between two compared documents.</summary>
/// <param name="Field">The property name, such as <c>Title</c> or <c>Author</c>.</param>
/// <param name="Before">The value in the open document, or <see langword="null"/>.</param>
/// <param name="After">The value in the other document, or <see langword="null"/>.</param>
[DebuggerDisplay("DocumentMetadataDifference: {Field}")]
public sealed record DocumentMetadataDifference(string Field, string? Before, string? After);
