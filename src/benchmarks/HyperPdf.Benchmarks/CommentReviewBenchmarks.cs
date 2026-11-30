// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using BenchmarkDotNet.Attributes;
using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.ViewModels;
using HyperPdf.ViewModels.Markup;
using HyperPdf.ViewModels.Output;
using HyperPdf.ViewModels.Tests;
using ReactiveUI.Primitives;

namespace HyperPdf.Benchmarks;

/// <summary>Measures the local comment review tools on a marked report.</summary>
public class CommentReviewBenchmarks
{
    /// <summary>The number of marked pages.</summary>
    private const int Pages = 100;

    /// <summary>Leaves a note accepted on every third page.</summary>
    private const int AcceptedEvery = 3;

    /// <summary>The review choice for showing only completed notes.</summary>
    private const int Completed = (int)ReviewState.Completed + 1;

    /// <summary>The colour sort position in the note filter.</summary>
    private const int ByColour = 4;

    /// <summary>The note fixture's first colour.</summary>
    private const uint Amber = 0xFFF59E0B;

    /// <summary>The note fixture's second colour.</summary>
    private const uint Blue = 0xFF3B82F6;

    /// <summary>The document's test services.</summary>
    private TestServices _services = null!;

    /// <summary>The owner of the document tab.</summary>
    private MainViewModel _main = null!;

    /// <summary>The comment tools under test.</summary>
    private AnnotationsViewModel _notes = null!;

    /// <summary>Creates a comment on each page and records its review decisions.</summary>
    /// <returns>A task representing setup.</returns>
    [GlobalSetup]
    public async Task SetupAsync()
    {
        _services = new();
        _main = new(_services.Services);
        await TestServices.OpenAndWaitAsync(_main, [_services.CreateDocument("comment-review.pdf", Pages)]);
        var tab = _main.SelectedTab!;
        var editor = DocumentFeature<IAnnotationEditor>.Get(tab.TryGetDocument()!)!;
        for (var page = 0; page < Pages; page++)
        {
            var note = editor.AddNote(page, default, "Check the reading order", (page & 1) == 0 ? Amber : Blue);
            _ = editor.AddReply(page, note, "Checked the headings", ReviewState.Accepted);
            if (page % AcceptedEvery != 0)
            {
                _ = editor.AddReply(page, note, "Review complete", ReviewState.Completed);
            }
        }

        _notes = tab.Annotations;
        _ = _notes.ShowItems();
    }

    /// <summary>Closes the document and its test services.</summary>
    [GlobalCleanup]
    public void Cleanup()
    {
        _main.Dispose();
        _services.Dispose();
    }

    /// <summary>Applies a review filter, sorts by colour, opens one history and writes the visible notes.</summary>
    /// <returns>Whether the summary was written.</returns>
    [Benchmark]
    public async Task<bool> FilterSortReadHistoryAndSaveSummary()
    {
        _notes.FilterReview = Completed;
        _notes.SortOrder = ByColour;
        _notes.Select(_notes.VisibleItems[0].Annotation);
        using var history = _notes.ShowReviewHistoryInteraction.RegisterHandler(static context =>
        {
            _ = context.Input.RepliesText;
            context.SetOutput(RxVoid.Default);
        });
        _ = await _notes.ShowReviewHistoryCommand.Execute().ToTask();

        AnnotationItemViewModel[] snapshot = [.. _notes.VisibleItems];
        _notes.FilterReview = 0;
        _notes.SortOrder = 0;
        return await LocalReviewReports.WriteCommentsAsync(Stream.Null, snapshot, CancellationToken.None);
    }
}
