// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.ViewModels.Markup;

/// <summary>A paragraph being retyped as one text.</summary>
/// <param name="Lines">The numbers of its lines.</param>
/// <param name="Words">The words it had when the retyping began, joined into one run, to tell whether they changed.</param>
[DebuggerDisplay("ParagraphRetype: {Lines.Length} lines")]
internal sealed record ParagraphRetype(int[] Lines, string Words);
