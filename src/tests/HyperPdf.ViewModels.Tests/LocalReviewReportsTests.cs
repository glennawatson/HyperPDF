// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text;
using HyperPdf.Core.Annotations;
using HyperPdf.Core.Geometry;
using HyperPdf.ViewModels.Finding;
using HyperPdf.ViewModels.FormFilling;
using HyperPdf.ViewModels.Markup;
using HyperPdf.ViewModels.Output;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.Interchange;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Tests portable local exports without opening an external application.</summary>
public sealed class LocalReviewReportsTests
{
    /// <summary>The location of the comments in the command fixture.</summary>
    private static readonly PagePoint NoteAt = new(30, 30);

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

    /// <summary>Verifies that the save command respects the visible filter and does not write a file on cancellation.</summary>
    /// <param name="asPdf">Whether the reader picked PDF instead of text.</param>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task SaveCommentSummary_SavesOnlyVisibleComments(bool asPdf, CancellationToken token)
    {
        const int pageCount = 2;
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("review.pdf", pageCount)]);
        var tab = main.SelectedTab!;
        var notes = tab.Annotations;
        var noteText = "Note to keep";
        using var prompt = notes.PromptInteraction.RegisterHandler(context => context.SetOutput(noteText));
        _ = await notes.AddNote(0, NoteAt).ToTask(token);
        noteText = "Note to hide";
        _ = await notes.AddNote(1, NoteAt).ToTask(token);
        _ = notes.SetStatus(notes.Items[0].Annotation, ReviewState.Accepted);
        notes.FilterReview = (int)ReviewState.Accepted + 1;
        using var format = notes.CommentSummaryFormatInteraction.RegisterHandler(context => context.SetOutput(asPdf));
        var path = Path.Combine(test.Directory, asPdf ? "review-comment-summary.pdf" : "review-comment-summary.txt");
        string? destination = null;
        using var picker = tab.ExportInteraction.RegisterHandler(context => context.SetOutput(destination));

        _ = await notes.SaveCommentSummaryCommand.Execute().ToTask(token);
        await Assert.That(Directory.GetFiles(test.Directory, "*comment-summary*")).IsEmpty();

        destination = path;
        _ = await notes.SaveCommentSummaryCommand.Execute().ToTask(token);
        var content = await ReadCommentSummaryAsync(path, asPdf, token);

        await Assert.That(content).Contains("Note to keep");
        await Assert.That(content).Contains("Accepted");
        await Assert.That(content).DoesNotContain("Note to hide");
    }

    /// <summary>Verifies that the PDF preserves page order and replies, embeds fonts and repeats the headings through a long note.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task WriteCommentsPdf_WrapsAndTagsTheReport(CancellationToken token)
    {
        const int longNoteLines = 100;
        const int totalColumns = 5;
        const string secondNote = "Second note";
        const string tailMarker = "TailMarker";
        var longNote = string.Concat(Enumerable.Repeat("Text that wraps in the column.\n", longNoteLines).Append(tailMarker));
        AnnotationItemViewModel[] notes =
        [
            new(new(1, 0, AnnotationKind.Note, default, 0, secondNote, "Alex"), "Appendix", []),
            new(new(0, 0, AnnotationKind.Note, default, 0, longNote, "Camille"), "iii", [new(1, "Looks good", "Reader", ReviewState.Accepted)]),
        ];
        await using var output = new MemoryStream();
        var written = await LocalReviewReports.WriteCommentsPdfAsync(output, notes, token);
        var bytes = output.ToArray();
        using var pdf = await PdfDocumentReader.OpenAsync(bytes, null, token);
        var tree = PdfDocumentTagged.GetStructureTree(pdf)!;
        var root = tree.Roots[0];
        var table = root.Kids.Single(static item => item.Element?.RawType == "Table").Element!;
        var headerCount = table.Kids.SelectMany(static row => row.Element!.Kids).Count(static item => item.Element?.RawType == "TH");
        var pages = new string[pdf.PageCount];
        for (var page = 0; page < pages.Length; page++)
        {
            pages[page] = (await PdfDocumentText.GetTextPageAsync(pdf, page, token)).Text;
        }

        var first = pages[0];
        var last = pages[^1];
        var text = string.Join('\n', pages);
        var endOfFirstNote = text.IndexOf(tailMarker, StringComparison.Ordinal);

        await Assert.That(written).IsTrue();
        await Assert.That(tree.IsMarked).IsTrue();
        await Assert.That(root.Kids[0].Element?.RawType).IsEqualTo("H1");
        await Assert.That(headerCount).IsEqualTo(totalColumns);
        await Assert.That(Encoding.Latin1.GetString(bytes)).Contains("/FontFile2");
        await Assert.That(pdf.PageCount).IsGreaterThan(1);
        await Assert.That(first).Contains("iii");
        await Assert.That(first).Contains("Camille");
        await Assert.That(first).Contains("Reader: Looks good");
        await Assert.That(first).DoesNotContain(secondNote);
        await Assert.That(last).Contains("Replies");
        await Assert.That(last).Contains("Appendix");
        await Assert.That(last).Contains(secondNote);
        await Assert.That(endOfFirstNote).IsGreaterThanOrEqualTo(0);
        await Assert.That(text.IndexOf(secondNote, StringComparison.Ordinal)).IsGreaterThan(endOfFirstNote);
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

    /// <summary>Reads the contents of either report format.</summary>
    /// <param name="path">The saved file.</param>
    /// <param name="asPdf">Whether the report is a PDF.</param>
    /// <param name="token">Cancels the read.</param>
    /// <returns>The report text.</returns>
    private static async Task<string> ReadCommentSummaryAsync(string path, bool asPdf, CancellationToken token)
    {
        if (!asPdf)
        {
            return await File.ReadAllTextAsync(path, token);
        }

        using var pdf = await PdfDocumentReader.OpenAsync(path, null, token);
        var page = await PdfDocumentText.GetTextPageAsync(pdf, 0, token);
        return page.Text;
    }
}
