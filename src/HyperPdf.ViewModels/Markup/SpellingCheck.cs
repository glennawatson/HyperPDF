// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Reading;

namespace HyperPdf.ViewModels.Markup;

/// <summary>What a spelling check of typed text found.</summary>
/// <param name="Text">The text that was checked.</param>
/// <param name="Word">The last misspelled word, or an empty range when every word is spelled right.</param>
/// <param name="Suggestions">The corrections for that word, the likeliest first.</param>
/// <param name="Misspelled">The place of each misspelled word, in the order of the text.</param>
[DebuggerDisplay("SpellingCheck: {Misspelled.Length} misspelled")]
internal sealed record SpellingCheck(string Text, TextRange Word, string[] Suggestions, TextRange[] Misspelled)
{
    /// <summary>Gets the check of no text.</summary>
    internal static SpellingCheck None { get; } = new(string.Empty, default, [], []);
}
