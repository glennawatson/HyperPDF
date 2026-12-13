// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using BenchmarkDotNet.Attributes;
using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels.Dialogs;
using HyperPdf.ViewModels.Finding;
using HyperPdf.ViewModels.Markup;
using HyperPdf.ViewModels.Output;
using HyperPdf.ViewModels.Tests;
using ReactiveUI.Primitives;

namespace HyperPdf.Benchmarks;

/// <summary>Measures reading order, redaction selection and editable comment export.</summary>
public class OfflineReviewToolsBenchmarks
{
    /// <summary>The number of pages to split.</summary>
    private const int PageCount = 8;

    /// <summary>The word's character count in the redaction fixture.</summary>
    private const int MatchLength = 4;

    /// <summary>The match rectangle on each page.</summary>
    private static readonly PageRect RedactionBounds = new(10, 10, 20, 10);

    /// <summary>A title that differs between two compared documents.</summary>
    private static readonly DocumentMetadataDifference ChangedTitle = new("Title", "Quarterly report", "Quarterly report, revised");

    /// <summary>The settings and files created for the run.</summary>
    private TestServices _test = null!;

    /// <summary>The document with editable tagged regions.</summary>
    private IDocument _tagged = null!;

    /// <summary>The document with a review comment.</summary>
    private IDocument _comments = null!;

    /// <summary>The comments used by both summary formats.</summary>
    private AnnotationItemViewModel[] _summary = [];

    /// <summary>Creates the local inputs outside the measurement.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _test = new();
        _tagged = Open("tagged.pdf", TestPdf.CreateTagged());
        _comments = Open("comments.pdf", TestPdf.CreateWithFreeText());
        _summary = new AnnotationItemViewModel[PageCount];
        for (var page = 0; page < _summary.Length; page++)
        {
            _summary[page] = new(
                new(page, 0, AnnotationKind.Note, RedactionBounds, 0, "Check that the table uses the correct totals and includes the review changes.", "Reviewer"),
                (page + 1).ToString(CultureInfo.InvariantCulture),
                [new(1, "The totals match the source.", "Editor", ReviewState.Completed)]);
        }
    }

    /// <summary>Closes the documents and removes their generated files.</summary>
    [GlobalCleanup]
    public void Cleanup()
    {
        _tagged.Dispose();
        _comments.Dispose();
        _test.Dispose();
    }

    /// <summary>Finds the editable regions behind the reading order overlay.</summary>
    /// <returns>The page's tagged regions.</returns>
    [Benchmark]
    public Task<TagReadingRegion[]> ReadVisualOrder() => DocumentFeature<ITagEditor>.Get(_tagged)!.ReadRegions(0).ToTask(CancellationToken.None);

    /// <summary>Collects page rectangles from the matches selected for redaction.</summary>
    /// <returns>The number of pages with a selected match.</returns>
    [Benchmark]
    public int SelectSearchRedactions()
    {
        List<SearchResultItemViewModel> results = [with(PageCount)];
        for (var page = 0; page < PageCount; page++)
        {
            results.Add(new(page, 0, new(new(page, 0, MatchLength), [RedactionBounds]), "Word"));
        }

        var review = new RedactionMatchesViewModel(results) { ChosenRows = ChoiceRows.All(PageCount) };
        return review.GetBounds().Count;
    }

    /// <summary>Exports editable comments to an FDF file.</summary>
    /// <returns>The encoded comment data.</returns>
    [Benchmark]
    public byte[] ExportEditableComments() => DocumentFeature<ICommentDataExchange>.Get(_comments)!.Export(CancellationToken.None);

    /// <summary>Writes the visible comments using the existing text report.</summary>
    /// <returns>Whether the text was written.</returns>
    [Benchmark]
    public Task<bool> WriteCommentSummaryText() => LocalReviewReports.WriteCommentsAsync(Stream.Null, [.. _summary], CancellationToken.None);

    /// <summary>Writes the same visible comments as a tagged PDF report.</summary>
    /// <returns>Whether the PDF was written.</returns>
    [Benchmark]
    public Task<bool> WriteCommentSummaryPdf() => LocalReviewReports.WriteCommentsPdfAsync(Stream.Null, [.. _summary], CancellationToken.None);

    /// <summary>Writes the line the review history shows for a reply that sets a status.</summary>
    /// <returns>The line.</returns>
    [Benchmark]
    public string DescribeReviewReply() => ReviewHistoryText.Describe(_summary[0].Replies[0]);

    /// <summary>Writes the line a comparison shows for a document property that differs.</summary>
    /// <returns>The line.</returns>
    [Benchmark]
    public string DescribeMetadataDifference() => MetadataDifferenceText.Describe(ChangedTitle);

    /// <summary>Opens a generated local fixture.</summary>
    /// <param name="name">The new file name.</param>
    /// <param name="bytes">The generated PDF.</param>
    /// <returns>The open PDF.</returns>
    private IDocument Open(string name, byte[] bytes) => _test.Services.Engine.Open(_test.CreateDocument(name, bytes), null);
}
