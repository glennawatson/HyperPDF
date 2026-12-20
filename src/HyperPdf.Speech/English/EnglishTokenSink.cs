// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace HyperPdf.Speech.English;

/// <summary>Adds each word of a number said aloud as a token that points into the word's own string.</summary>
/// <param name="Tokens">The tokens.</param>
internal readonly record struct EnglishTokenSink(List<EnglishToken> Tokens) : IWordSink
{
    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Add(string word) => Tokens.Add(new(word, 0, word.Length, false));
}
