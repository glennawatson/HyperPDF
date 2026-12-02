// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text;
using HyperPdf.Core.Annotations;
using HyperPdfLibrary.Creation;

namespace HyperPdf.ViewModels.Output;

/// <summary>Writes readable local snapshots of the matches or comments the reader chose to keep.</summary>
internal static class LocalReviewReports
{
    /// <summary>Writes the visible results without retaining the open document.</summary>
    /// <param name="stream">The report destination.</param>
    /// <param name="results">A snapshot of the visible results.</param>
    /// <param name="token">Stops writing.</param>
    /// <returns>Whether the report is ready to keep.</returns>
    internal static async Task<bool> WriteSearchAsync(Stream stream, SearchResultItemViewModel[] results, CancellationToken token)
    {
        await using var writer = new StreamWriter(stream, Encoding.UTF8, leaveOpen: true);
        var header = string.Join(',', Cell(UiText.Get("Page")), Cell(UiText.Get("Source")), Cell(UiText.Get("Match")));
        await writer.WriteLineAsync(header.AsMemory(), token).ConfigureAwait(false);
        foreach (var result in results)
        {
            var row = string.Join(',', Cell(result.PageNumber.ToString(CultureInfo.InvariantCulture)), Cell(result.Source), Cell(result.Context));
            await writer.WriteLineAsync(row.AsMemory(), token).ConfigureAwait(false);
        }

        return true;
    }

    /// <summary>Writes a tagged, page-ordered PDF summary with repeating column headings.</summary>
    /// <param name="stream">The report destination.</param>
    /// <param name="notes">A snapshot of the notes shown by the active filters.</param>
    /// <param name="token">Stops layout and writing.</param>
    /// <returns>Whether the report is ready to keep.</returns>
    internal static async Task<bool> WriteCommentsPdfAsync(Stream stream, AnnotationItemViewModel[] notes, CancellationToken token)
    {
        const float pageColumnWidth = 64;
        const float compactColumnWeight = 2;
        const float commentColumnWeight = 5;
        const float repliesColumnWeight = 4;
        token.ThrowIfCancellationRequested();
        Array.Sort(notes, CompareNotes);
        var title = UiText.Get("Comment summary");
        var language = CultureInfo.CurrentUICulture.Name;
        var creator = new PdfDocumentCreator(new() { Title = title, Tagged = true, Language = language.Length > 0 ? language : "en" });
        PdfTableColumn<AnnotationItemViewModel>[] columns =
        [
            new(UiText.Get("Page"), static note => note.PageLabel) { Width = PdfTableColumnWidth.Fixed(pageColumnWidth) },
            new(UiText.Get("Author"), static note => note.AuthorName) { Width = PdfTableColumnWidth.Proportional(compactColumnWeight) },
            new(UiText.Get("Review status"), static note => note.Status == ReviewState.None ? null : note.Status.ToString()) { Width = PdfTableColumnWidth.Proportional(compactColumnWeight) },
            new(UiText.Get("Comment"), static note => $"{note.KindName}\n{note.Annotation.Contents}") { Width = PdfTableColumnWidth.Proportional(commentColumnWeight) },
            new(UiText.Get("Replies"), static note => note.RepliesText) { Width = PdfTableColumnWidth.Proportional(repliesColumnWeight) },
        ];
        var table = PdfFlowTable.FromRecords(notes, columns, token).WithStyle(PdfFlowTableStyle.Report, token);

        _ = creator.AddFlow([new PdfFlowHeading(1, title), table], token);
        var saved = await creator.SaveAsync(stream, token).ConfigureAwait(false);
        return saved.PageCount > 0;
    }

    /// <summary>Writes a page-ordered text summary with replies and review states.</summary>
    /// <param name="stream">The report destination.</param>
    /// <param name="notes">A snapshot of the notes shown by the active filters.</param>
    /// <param name="token">Stops writing.</param>
    /// <returns>Whether the report is ready to keep.</returns>
    internal static async Task<bool> WriteCommentsAsync(Stream stream, AnnotationItemViewModel[] notes, CancellationToken token)
    {
        await using var writer = new StreamWriter(stream, Encoding.UTF8, leaveOpen: true);
        Array.Sort(notes, CompareNotes);
        var replies = new StringBuilder();
        foreach (var note in notes)
        {
            var heading = $"{note.Heading} · {note.AuthorName}";
            await writer.WriteLineAsync(heading.AsMemory(), token).ConfigureAwait(false);
            await writer.WriteLineAsync(note.Annotation.Contents.AsMemory(), token).ConfigureAwait(false);
            _ = replies.Clear();
            note.AppendReplies(replies);
            await writer.WriteLineAsync(replies, token).ConfigureAwait(false);
        }

        return true;
    }

    /// <summary>Quotes a CSV cell and keeps document text from opening as a spreadsheet formula.</summary>
    /// <param name="value">The cell text.</param>
    /// <returns>The escaped cell.</returns>
    internal static string Cell(string value)
    {
        var first = value.AsSpan().TrimStart();
        var prefix = !first.IsEmpty && first[0] is '=' or '+' or '-' or '@' ? "'" : string.Empty;
        var escaped = value.Replace("\"", "\"\"", StringComparison.Ordinal);
        return $"\"{prefix}{escaped}\"";
    }

    /// <summary>Orders comments by physical page and then by their order on that page.</summary>
    /// <param name="left">The first comment.</param>
    /// <param name="right">The second comment.</param>
    /// <returns>The sort order of the two comments.</returns>
    private static int CompareNotes(AnnotationItemViewModel left, AnnotationItemViewModel right)
    {
        var page = left.Annotation.PageIndex.CompareTo(right.Annotation.PageIndex);
        return page != 0 ? page : left.Annotation.Index.CompareTo(right.Annotation.Index);
    }
}
