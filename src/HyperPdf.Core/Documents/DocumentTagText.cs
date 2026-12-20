// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Core.Documents;

/// <summary>The start of what a tag holds on a page, so a list of tags can say which link or paragraph each one is.</summary>
/// <param name="TagId">The tag's object number.</param>
/// <param name="Text">The start of the tag's text, on one line.</param>
[DebuggerDisplay("DocumentTagText: {TagId} {Text}")]
public readonly record struct DocumentTagText(int TagId, string Text);
