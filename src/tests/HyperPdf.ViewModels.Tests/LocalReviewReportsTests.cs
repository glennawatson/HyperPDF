// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text;
using HyperPdf.ViewModels.Finding;
using HyperPdf.ViewModels.Output;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Tests portable local exports without opening an external application.</summary>
public sealed class LocalReviewReportsTests
{
    /// <summary>Verifies that quotes remain literal and formula-like PDF text is escaped.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task WriteSearch_EscapesSpreadsheetCells(CancellationToken token)
    {
        await using var stream = new MemoryStream();
        SearchResultItemViewModel[] results = [new(0, 0, null, " =1+\"quoted\"") { IsBookmark = true }];
        var written = await LocalReviewReports.WriteSearchAsync(stream, results, token);
        var text = Encoding.UTF8.GetString(stream.ToArray());

        await Assert.That(written).IsTrue();
        await Assert.That(text).Contains("\"1\",\"Bookmark\",\"' =1+\"\"quoted\"\"\"");
    }
}
