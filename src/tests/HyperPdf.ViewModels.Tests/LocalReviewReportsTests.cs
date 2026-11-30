// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text;
using HyperPdf.ViewModels.Finding;
using HyperPdf.ViewModels.FormFilling;
using HyperPdf.ViewModels.Output;
using HyperPdfLibrary.Interchange;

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

    /// <summary>Combines both response formats with one named column per field.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task CombinesFdfAndXfdfResponses(CancellationToken token)
    {
        using var test = new TestServices();
        var first = new PdfInterchangeData();
        first.Fields.Add(new("Name", ["Lana, Jr."]));
        var second = new PdfInterchangeData();
        second.Fields.Add(new("Other", ["=4"]));
        var fdf = Path.Combine(test.Directory, "first.fdf");
        var xfdf = Path.Combine(test.Directory, "second.xfdf");
        await File.WriteAllBytesAsync(fdf, FdfWriter.Write(first), token);
        await File.WriteAllBytesAsync(xfdf, XfdfWriter.Write(second), token);
        await using var output = new MemoryStream();

        var saved = await FormResponsesCsv.WriteAsync(output, [fdf, xfdf], token);
        var csv = Encoding.UTF8.GetString(output.ToArray());

        await Assert.That(saved).IsTrue();
        await Assert.That(csv).Contains("\"Source file\",\"Name\",\"Other\"");
        await Assert.That(csv).Contains("\"first.fdf\",\"Lana, Jr.\",\"\"");
        await Assert.That(csv).Contains("\"second.xfdf\",\"\",\"'=4\"");
    }
}
