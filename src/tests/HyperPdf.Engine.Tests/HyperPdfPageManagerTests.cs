// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Forms;
using HyperPdf.Core.Geometry;
using HyperPdfLibrary;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.Tests.Editing;
using ReactiveUI.Primitives;

namespace HyperPdf.Engine.Tests;

/// <summary>Checks the adapter's transactional page edits and retained import sources.</summary>
public sealed class HyperPdfPageManagerTests
{
    /// <summary>The generated document's page count.</summary>
    private const int PageCount = 3;

    /// <summary>The source page moved to the beginning.</summary>
    private const int LastPage = 2;

    /// <summary>The second book's first page after insertion.</summary>
    private const int ImportedPage = 3;

    /// <summary>The merged document's page count.</summary>
    private const int MergedPageCount = 5;

    /// <summary>The merged outline entry count.</summary>
    private const int OutlineCount = 4;

    /// <summary>The generated page's width.</summary>
    private const float PageWidth = 612;

    /// <summary>The generated page's height.</summary>
    private const float PageHeight = 792;

    /// <summary>The note's horizontal position.</summary>
    private const float NoteX = 100;

    /// <summary>The visible note's vertical position.</summary>
    private const float VisibleY = 100;

    /// <summary>The removed note's vertical position.</summary>
    private const float RemovedY = 150;

    /// <summary>The notes' colour.</summary>
    private const uint NoteColor = 0xFFFF00;

    /// <summary>A clockwise quarter turn.</summary>
    private const int QuarterTurn = 90;

    /// <summary>The unedited page order.</summary>
    private const string OriginalTexts = "Page 1,Page 2,Page 3";

    /// <summary>The author retained through cache invalidation.</summary>
    private const string Author = "Page test author";

    /// <summary>The visible annotation's text.</summary>
    private const string VisibleNote = "Visible page note";

    /// <summary>The removed annotation's text.</summary>
    private const string RemovedNote = "Removed page note";

    /// <summary>The number of overlapping read and edit rounds.</summary>
    private const int ConcurrentRounds = 300;

    /// <summary>The concurrent readers.</summary>
    private const int ReaderCount = 2;

    /// <summary>The small render target's edge.</summary>
    private const int RenderEdge = 32;

    /// <summary>The bytes per BGRA pixel.</summary>
    private const int PixelBytes = 4;

    /// <summary>How long the writer waits for a reader to finish one pass before the readers count as stuck. It limits a stall, not the whole run, so a slow machine still passes.</summary>
    private static readonly TimeSpan ReaderStallLimit = TimeSpan.FromSeconds(30);

    /// <summary>A selection of the first page.</summary>
    private static readonly int[] FirstSelection = [0];

    /// <summary>A selection of the second page.</summary>
    private static readonly int[] SecondSelection = [1];

    /// <summary>A selection of the last page.</summary>
    private static readonly int[] LastSelection = [LastPage];

    /// <summary>An extraction in reverse endpoint order.</summary>
    private static readonly int[] ExtractionSelection = [LastPage, 0];

    /// <summary>A selection of all pages.</summary>
    private static readonly int[] AllSelection = [0, 1, LastPage];

    /// <summary>Every supported edit changes page order or geometry and survives undo and redo.</summary>
    /// <param name="kind">The operation.</param>
    /// <param name="page">The selected page.</param>
    /// <param name="value">The turn or destination.</param>
    /// <param name="expected">The resulting page texts in order.</param>
    /// <param name="label">The history label.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(PageEditKind.Delete, 1, 0, "Page 1,Page 3", "Delete pages")]
    [Arguments(PageEditKind.Rotate, 1, 90, "Page 1,Page 2,Page 3", "Rotate pages")]
    [Arguments(PageEditKind.Move, 2, 0, "Page 3,Page 1,Page 2", "Move pages")]
    [Arguments(PageEditKind.Duplicate, 1, 3, "Page 1,Page 2,Page 3,Page 2", "Duplicate pages")]
    public async Task EditsHaveOneLabelledHistoryEntry(PageEditKind kind, int page, int value, string expected, string label)
    {
        using var document = Open(EditingTestDocuments.CreateFlat(PageCount));
        var manager = HyperPdf.Engine.HyperPdfDocumentPageManagement.GetPageManager(document);
        await manager.Apply(new(kind, new[] { page }, value)).ToTask();
        await Assert.That(Texts(document)).IsEqualTo(expected);
        await Assert.That(manager.UndoLabel).IsEqualTo(label);
        await Assert.That(PdfDocumentEditing.GetHistory(document.Document).UndoCount).IsEqualTo(1);
        await Assert.That(document.PageCount).IsEqualTo(document.Document.PageCount);
        await Assert.That(HyperPdf.Engine.HyperPdfDocumentAnnotationEditing.GetHasUnsavedChanges(document)).IsTrue();
        if (kind == PageEditKind.Rotate)
        {
            await Assert.That(HyperPdf.Engine.HyperPdfNavigation.GetPageSizes(document)[page].Width).IsEqualTo(PageHeight);
            await Assert.That(HyperPdf.Engine.HyperPdfNavigation.GetPageSizes(document)[page].Height).IsEqualTo(PageWidth);
        }

        await Assert.That(await manager.Undo().ToTask()).IsTrue();
        await Assert.That(Texts(document)).IsEqualTo(OriginalTexts);
        await Assert.That(document.PageCount).IsEqualTo(PageCount);
        await Assert.That(manager.RedoLabel).IsEqualTo(label);
        await Assert.That(await manager.Redo().ToTask()).IsTrue();
        await Assert.That(Texts(document)).IsEqualTo(expected);
        await using var saved = new MemoryStream();
        await Assert.That(HyperPdf.Engine.HyperPdfDocumentAnnotationEditing.Save(document, saved, null)).IsTrue();
        using var reopened = new HyperPdfTestDocument(saved.ToArray());
        await Assert.That(reopened.Document.PageCount).IsEqualTo(document.PageCount);
        if (kind != PageEditKind.Rotate)
        {
            return;
        }

        await Assert.That(reopened.Document.GetPageSizes()[page].Width).IsEqualTo(PageHeight);
    }

    /// <summary>Undo and redo of a page edit put back the page sizes kept from before and after it, without reading the pages.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task UndoAndRedoPutBackTheKeptPageSizes()
    {
        using var document = Open(EditingTestDocuments.CreateFlat(PageCount));
        var manager = HyperPdf.Engine.HyperPdfDocumentPageManagement.GetPageManager(document);
        var before = Volatile.Read(ref document.PageSizes);
        await manager.Apply(new(PageEditKind.Rotate, SecondSelection, QuarterTurn)).ToTask();
        var rotated = Volatile.Read(ref document.PageSizes);

        _ = await manager.Undo().ToTask();
        var undone = Volatile.Read(ref document.PageSizes);
        _ = await manager.Redo().ToTask();
        var redone = Volatile.Read(ref document.PageSizes);

        await Assert.That(rotated[1].Width).IsEqualTo(PageHeight);
        await Assert.That(ReferenceEquals(undone, before)).IsTrue();
        await Assert.That(ReferenceEquals(redone, rotated)).IsTrue();
        await Assert.That(undone[1].Width).IsEqualTo(PageWidth);
    }

    /// <summary>Multiple source files form one edit and retain copied fields, outlines and links through redo and saving.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task MultipleImportsRetainStructuresAcrossUndoAndSave()
    {
        var first = Path.Combine(Path.GetTempPath(), $"page-import-{Guid.NewGuid():N}.pdf");
        var second = Path.Combine(Path.GetTempPath(), $"page-import-{Guid.NewGuid():N}.pdf");
        try
        {
            await File.WriteAllBytesAsync(first, CarryTestDocuments.CreateBook());
            await File.WriteAllBytesAsync(second, CarryTestDocuments.CreateBook());
            using var document = Open(EditingTestDocuments.CreateFlat(1));
            await HyperPdf.Engine.HyperPdfDocumentPageManagement.GetPageManager(document).Insert(1, [first, second]).ToTask();
            await Assert.That(document.PageCount).IsEqualTo(MergedPageCount);
            await Assert.That(HyperPdf.Engine.HyperPdfDocumentPageManagement.GetPageManager(document).UndoLabel).IsEqualTo("Insert pages");
            await Assert.That(PdfDocumentEditing.GetHistory(document.Document).UndoCount).IsEqualTo(1);
            await Assert.That(await HyperPdf.Engine.HyperPdfDocumentPageManagement.GetPageManager(document).Undo().ToTask()).IsTrue();
            await Assert.That(document.PageCount).IsEqualTo(1);
            await Assert.That(await HyperPdf.Engine.HyperPdfDocumentPageManagement.GetPageManager(document).Redo().ToTask()).IsTrue();
            await using var saved = new MemoryStream();
            await Assert.That(HyperPdf.Engine.HyperPdfDocumentAnnotationEditing.Save(document, saved, null)).IsTrue();
            using var reopened = new HyperPdfTestDocument(saved.ToArray());
            await AssertStructures(reopened.Document);
        }
        finally
        {
            File.Delete(first);
            File.Delete(second);
        }
    }

    /// <summary>A failed later import leaves the target and history unchanged.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task FailedImportDoesNotPartiallyInsert()
    {
        var source = Path.Combine(Path.GetTempPath(), $"page-import-{Guid.NewGuid():N}.pdf");
        try
        {
            await File.WriteAllBytesAsync(source, CarryTestDocuments.CreateBook());
            using var document = Open(EditingTestDocuments.CreateFlat(PageCount));
            await Assert.That(async () => await HyperPdf.Engine.HyperPdfDocumentPageManagement.GetPageManager(document).Insert(1, [source, $"{source}.missing"]).ToTask())
                .Throws<PdfException>();
            await Assert.That(Texts(document)).IsEqualTo(OriginalTexts);
            await Assert.That(PdfDocumentEditing.GetHistory(document.Document).UndoCount).IsEqualTo(0);
        }
        finally
        {
            File.Delete(source);
        }
    }

    /// <summary>Extraction writes the selected order without changing history, and cancellation leaves pages untouched.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ExtractionAndCancellationDoNotEditTheSource()
    {
        using var document = Open(EditingTestDocuments.CreateFlat(PageCount));
        await using var output = new MemoryStream();
        await HyperPdf.Engine.HyperPdfDocumentPageManagement.GetPageManager(document).Extract(ExtractionSelection, output).ToTask();
        using var extracted = PdfDocumentReader.Open(output.ToArray(), null);
        await Assert.That(string.Join(',', EditingTestDocuments.PageTexts(extracted))).IsEqualTo("Page 3,Page 1");
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        await Assert.That(async () => await HyperPdf.Engine.HyperPdfDocumentPageManagement.GetPageManager(document).Apply(new(PageEditKind.Delete, SecondSelection, 0)).ToTask(cancellation.Token))
            .Throws<OperationCanceledException>();
        await Assert.That(Texts(document)).IsEqualTo(OriginalTexts);
        await Assert.That(PdfDocumentEditing.GetHistory(document.Document).UndoCount).IsEqualTo(0);
    }

    /// <summary>A retained manager rejects actions after its document closes.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ClosedOwnerRejectsPageActions()
    {
        var document = Open(EditingTestDocuments.CreateFlat(PageCount));
        var manager = HyperPdf.Engine.HyperPdfDocumentPageManagement.GetPageManager(document);
        document.Dispose();
        await Assert.That(manager.UndoLabel).IsNull();
        await Assert.That(manager.RedoLabel).IsNull();
        await Assert.That(async () => await manager.Undo().ToTask()).Throws<ObjectDisposedException>();
        await Assert.That(async () => await manager.Apply(new(PageEditKind.Move, LastSelection, 0)).ToTask())
            .Throws<ObjectDisposedException>();
    }

    /// <summary>An invalid edit rolls back without adding history or changing the adapter's page cache.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task RejectedDeleteLeavesPagesAndHistoryUntouched()
    {
        using var document = Open(EditingTestDocuments.CreateFlat(PageCount));
        await Assert.That(async () => await HyperPdf.Engine.HyperPdfDocumentPageManagement.GetPageManager(document).Apply(
            new(
                PageEditKind.Delete,
                AllSelection,
                0)).ToTask())
            .Throws<ArgumentException>();
        await Assert.That(Texts(document)).IsEqualTo(OriginalTexts);
        await Assert.That(document.PageCount).IsEqualTo(PageCount);
        await Assert.That(PdfDocumentEditing.GetHistory(document.Document).UndoCount).IsEqualTo(0);
        await Assert.That(HyperPdf.Engine.HyperPdfDocumentAnnotationEditing.GetHasUnsavedChanges(document)).IsFalse();
    }

    /// <summary>Removed annotations follow reordered and duplicated pages through history and stay omitted from saved files.</summary>
    /// <param name="kind">The page operation.</param>
    /// <param name="destination">The new page index.</param>
    /// <param name="expected">The pages carrying the visible annotation.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(PageEditKind.Move, 2, "2")]
    [Arguments(PageEditKind.Duplicate, 3, "0,3")]
    public async Task RemovedAnnotationsFollowPageEdits(PageEditKind kind, int destination, string expected)
    {
        using var document = Open(EditingTestDocuments.CreateFlat(PageCount));
        HyperPdf.Engine.HyperPdfDocumentAnnotationEditing.SetAuthor(document, Author);
        var kept = HyperPdf.Engine.HyperPdfDocumentAnnotationEditing.AddNote(document, 0, new(NoteX, VisibleY), VisibleNote, NoteColor);
        var removed = HyperPdf.Engine.HyperPdfDocumentAnnotationEditing.AddNote(document, 0, new(NoteX, RemovedY), RemovedNote, NoteColor);
        await Assert.That(kept).IsGreaterThanOrEqualTo(0);
        await Assert.That(HyperPdf.Engine.HyperPdfDocumentAnnotationEditing.SetRemoved(document, 0, removed, true)).IsTrue();
        await AssertNotes(document, "0");
        await HyperPdf.Engine.HyperPdfDocumentPageManagement.GetPageManager(document).Apply(new(kind, FirstSelection, destination)).ToTask();
        await AssertNotes(document, expected);
        await Assert.That(await HyperPdf.Engine.HyperPdfDocumentPageManagement.GetPageManager(document).Undo().ToTask()).IsTrue();
        await AssertNotes(document, "0");
        await Assert.That(await HyperPdf.Engine.HyperPdfDocumentPageManagement.GetPageManager(document).Redo().ToTask()).IsTrue();
        await AssertNotes(document, expected);
        await Assert.That(HyperPdf.Engine.HyperPdfDocumentAnnotationEditing.GetAuthor(document)).IsEqualTo(Author);
        await Assert.That(HyperPdf.Engine.HyperPdfDocumentAnnotationEditing.SetRemoved(document, destination, removed, false)).IsTrue();
        var restored = new List<PageAnnotation>();
        HyperPdf.Engine.HyperPdfDocumentAnnotationEditing.GetAnnotations(document, destination, restored);
        await Assert.That(restored.Exists(static annotation => annotation.Contents == RemovedNote)).IsTrue();
        await Assert.That(HyperPdf.Engine.HyperPdfDocumentAnnotationEditing.SetRemoved(document, destination, removed, true)).IsTrue();
        await using var saved = new MemoryStream();
        await Assert.That(HyperPdf.Engine.HyperPdfDocumentAnnotationEditing.Save(document, saved, null)).IsTrue();
        using var reopened = new HyperPdfTestDocument(saved.ToArray());
        await AssertNotes(reopened.Document, expected);
    }

    /// <summary>Readers of the last page remain safe while its page index is deleted, restored and moved.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task ReadersRemainSafeDuringPageEdits(CancellationToken cancellationToken)
    {
        using var document = Open(EditingTestDocuments.CreateFlat(PageCount));
        _ = HyperPdf.Engine.HyperPdfDocumentAnnotationEditing.AddNote(document, LastPage, new(NoteX, VisibleY), VisibleNote, NoteColor);
        using var progress = new SemaphoreSlim(0);
        var failures = new ConcurrentQueue<string>();
        var running = 1;
        var readers = new Task[ReaderCount];
        for (var index = 0; index < readers.Length; index++)
        {
            // The readers loop until the writer finishes, so they run on their own threads and never starve the writer's continuations.
            var job = new ReadJob(document, progress, failures, () => Volatile.Read(ref running) != 0, cancellationToken);
            readers[index] = DedicatedThread.Run(job, ReadWhileEditing, cancellationToken);
        }

        try
        {
            for (var round = 0; round < ConcurrentRounds; round++)
            {
                if (!await progress.WaitAsync(ReaderStallLimit, cancellationToken))
                {
                    failures.Enqueue($"The readers made no progress for {ReaderStallLimit} (round {round}).");
                    break;
                }

                await HyperPdf.Engine.HyperPdfDocumentPageManagement.GetPageManager(document).Apply(new(PageEditKind.Delete, LastSelection, 0)).ToTask(cancellationToken);
                _ = await HyperPdf.Engine.HyperPdfDocumentPageManagement.GetPageManager(document).Undo().ToTask(cancellationToken);
                await HyperPdf.Engine.HyperPdfDocumentPageManagement.GetPageManager(document).Apply(new(PageEditKind.Move, LastSelection, 0)).ToTask(cancellationToken);
                _ = await HyperPdf.Engine.HyperPdfDocumentPageManagement.GetPageManager(document).Undo().ToTask(cancellationToken);
            }
        }
        finally
        {
            Volatile.Write(ref running, 0);
            await Task.WhenAll(readers);
        }

        await Assert.That(failures).IsEmpty();
        await Assert.That(Texts(document)).IsEqualTo(OriginalTexts);
        var count = HyperPdf.Engine.HyperPdfText.GetCharacterCount(document, LastPage);
        await Assert.That(HyperPdf.Engine.HyperPdfText.GetText(document, LastPage, 0, count)).Contains("Page 3");
        await AssertNotes(document, "2");
    }

    /// <summary>Reads text, links, annotations and pixels until the writer completes, recording the first failure.</summary>
    /// <param name="job">The shared adapter and what signals, reports and bounds the loop.</param>
    private static void ReadWhileEditing(ReadJob job)
    {
        var (document, progress, failures, keepReading, cancellationToken) = job;
        var pixels = new byte[RenderEdge * RenderEdge * PixelBytes];
        var annotations = new List<PageAnnotation>();
        var info = new PageRenderInfo(LastPage, 1, PageRotation.None, 0, 0, RenderFlags.None);
        while (keepReading() && !cancellationToken.IsCancellationRequested)
        {
            try
            {
                _ = HyperPdf.Engine.HyperPdfText.GetCharacterCount(document, LastPage);
                _ = HyperPdf.Engine.HyperPdfNavigation.GetLinks(document, LastPage);
                annotations.Clear();
                DocumentFeature<IAnnotationEditor>.Cast(document)!.GetAnnotations(LastPage, annotations);
                _ = HyperPdf.Engine.HyperPdfRendering.Render(document, info, new(pixels, RenderEdge, RenderEdge, RenderEdge * PixelBytes));
            }
            catch (Exception exception)
            {
                if (failures.IsEmpty)
                {
                    failures.Enqueue(exception.ToString());
                }
            }

            _ = progress.Release();
        }
    }

    /// <summary>Checks which pages contain a visible note and that every removed note stays hidden.</summary>
    /// <param name="document">The current or saved document.</param>
    /// <param name="expected">The expected page indexes.</param>
    /// <returns>A task.</returns>
    private static async Task AssertNotes(HyperPdfDocument document, string expected)
    {
        var pages = new List<int>();
        var notes = new List<PageAnnotation>();
        for (var page = 0; page < document.PageCount; page++)
        {
            notes.Clear();
            DocumentFeature<IAnnotationEditor>.Cast(document)!.GetAnnotations(page, notes);
            await Assert.That(notes.Exists(static annotation => annotation.Contents == RemovedNote)).IsFalse();
            if (notes.Exists(static annotation => annotation.Contents == VisibleNote))
            {
                pages.Add(page);
            }
        }

        await Assert.That(string.Join(',', pages)).IsEqualTo(expected);
    }

    /// <summary>Checks the carried form, outline and page-link targets after reopening.</summary>
    /// <param name="document">The reopened saved document.</param>
    /// <returns>A task.</returns>
    private static async Task AssertStructures(HyperPdfDocument document)
    {
        await Assert.That(document.PageCount).IsEqualTo(MergedPageCount);
        await Assert.That(document.GetOutline().Length).IsEqualTo(OutlineCount);
        var fields = new List<FormField>();
        DocumentFeature<IFormFiller>.Cast(document)!.GetFields(ImportedPage, fields);
        await Assert.That(string.Join(',', fields.ConvertAll(static field => field.Name))).IsEqualTo("Name_1,Address_1.Street");
        var links = new List<int>();
        foreach (var link in document.GetLinks(ImportedPage))
        {
            links.Add(link.Target.PageIndex);
        }

        await Assert.That(string.Join(',', links)).IsEqualTo("4,4");
    }

    /// <summary>Opens an in-memory adapter for a generated PDF.</summary>
    /// <param name="bytes">The generated PDF.</param>
    /// <returns>The owned adapter.</returns>
    private static HyperPdfDocument Open(byte[] bytes) => new(SkiaTestDocuments.Open(bytes), "memory.pdf");

    /// <summary>Gets the current page text in page order.</summary>
    /// <param name="document">The edited adapter.</param>
    /// <returns>The comma-separated page text.</returns>
    private static string Texts(HyperPdfDocument document) => string.Join(',', EditingTestDocuments.PageTexts(document.Document));

    /// <summary>What one reading thread reads and reports to.</summary>
    /// <param name="Document">The shared adapter.</param>
    /// <param name="Progress">Signals a completed read round.</param>
    /// <param name="Failures">Receives actual exceptions.</param>
    /// <param name="KeepReading">Whether the edit loop is still running.</param>
    /// <param name="CancellationToken">Bounds the loop.</param>
    private sealed record ReadJob(HyperPdfDocument Document, SemaphoreSlim Progress, ConcurrentQueue<string> Failures, Func<bool> KeepReading, CancellationToken CancellationToken);
}
