// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;

namespace HyperPdf.Engine.Tests;

/// <summary>Checks offsets into the original text when searching a stored page.</summary>
public sealed class HyperPdfIndexedTextTests
{
    /// <summary>Folds a ligature and preserves the source offset and length for the highlight.</summary>
    /// <param name="token">Cancels the search.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task ExpandedLigatureStillHighlightsTheOriginalWord(CancellationToken token)
    {
        const string OriginalWord = "oﬃce";
        const int Limit = 10;
        const int SecondPage = 1;
        var result = HyperPdfIndexedText.Search("sample.pdf", ["first page", $"The {OriginalWord} is open."], "office", SearchOptions.FoldCompatibility, Limit, token);

        var match = result.Matches.Single();
        await Assert.That(match.PageIndex).IsEqualTo(SecondPage);
        await Assert.That(match.MatchLength).IsEqualTo(OriginalWord.Length);
        await Assert.That(match.Snippet.Substring(match.MatchStart, match.MatchLength)).IsEqualTo(OriginalWord);
    }
}
