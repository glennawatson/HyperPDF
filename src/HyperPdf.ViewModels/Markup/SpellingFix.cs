// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Reading;

namespace HyperPdf.ViewModels.Markup;

/// <summary>What to do about a misspelled word in text being typed.</summary>
/// <param name="Word">The word's place in the text.</param>
/// <param name="Replacement">The correction, or <see langword="null"/> to keep the word as it is spelled.</param>
[DebuggerDisplay("SpellingFix: {Replacement}")]
public sealed record SpellingFix(TextRange Word, string? Replacement);
