// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Core.Creation;

/// <summary>A paragraph. Line breaks in the text start new lines, and the text wraps to the page width.</summary>
/// <param name="Text">The paragraph's text.</param>
[DebuggerDisplay("CreationParagraph: {Text}")]
public sealed record CreationParagraph(string Text) : CreationBlock;
