// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using HyperPdf.Core.Documents;
using HyperPdfLibrary.Creation;
using HyperPdfLibrary.Document;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Tests shuffling a file's pages in and saving the document in parts that start at its bookmarks.</summary>
public sealed class PagePartsTests
{
    /// <summary>The pages of the open document.</summary>
    private const int OwnPages = 3;

    /// <summary>The pages of the file shuffled in.</summary>
    private const int FilePages = 2;

    /// <summary>The pages of the document split at bookmarks.</summary>
    private const int BookPages = 4;

    /// <summary>The source file for the split tests.</summary>
    private const string BookName = "book.pdf";

    /// <summary>The folder receiving the split parts.</summary>
    private const string PartsFolder = "parts";

    /// <summary>Where the file's pages land: after the document's first and second pages.</summary>
    private static readonly int[] ShuffledIn = [1, 3];

    /// <summary>The files the split makes.</summary>
    private static readonly string[] Parts = ["book-part-1.pdf", "book-part-2.pdf", "book-part-3.pdf", "book-part-4.pdf"];

    /// <summary>The file's pages go between the document's, are selected afterwards, and one undo takes them out.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ShufflesAFilesPagesIn()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("fronts.pdf", OwnPages)]);
        var backs = test.CreateDocument("backs.pdf", FilePages);
        var tab = main.SelectedTab!;
        using var choose = tab.Pages.InsertInteraction.RegisterHandler(context => context.SetOutput([backs]));

        _ = await tab.Pages.InterleaveCommand.Execute().ToTask();
        var afterShuffle = tab.PageCount;
        var selected = tab.Pages.SelectedPages.ToArray();
        _ = await tab.Pages.UndoCommand.Execute().ToTask();

        await Assert.That(afterShuffle).IsEqualTo(OwnPages + FilePages);
        await Assert.That(selected).IsEquivalentTo(ShuffledIn);
        await Assert.That(tab.PageCount).IsEqualTo(OwnPages);
    }

    /// <summary>Each top bookmark starts a part, and each part is saved as a file of its own. The sample has a bookmark on every page.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task SavesThePartsBetweenBookmarks()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument(BookName, BookPages)]);
        var tab = main.SelectedTab!;
        var folder = Path.Combine(test.Directory, PartsFolder);
        _ = Directory.CreateDirectory(folder);
        using var choose = tab.Pages.SplitFolderInteraction.RegisterHandler(context => context.SetOutput(folder));

        _ = await tab.Pages.SplitAtBookmarksCommand.Execute().ToTask();
        var written = new List<string>();
        foreach (var file in new DirectoryInfo(folder).GetFiles())
        {
            written.Add(file.Name);
        }

        await Assert.That(written).IsEquivalentTo(Parts);
    }

    /// <summary>Splits a document by a fixed number of pages and keeps the final short part.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task SavesThePartsByPageCount(CancellationToken token)
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument(BookName, OwnPages)]);
        var tab = main.SelectedTab!;
        var folder = Path.Combine(test.Directory, PartsFolder);
        _ = Directory.CreateDirectory(folder);
        using var rule = tab.Pages.SplitRuleInteraction.RegisterHandler(static context => context.SetOutput("2"));
        using var choose = tab.Pages.SplitFolderInteraction.RegisterHandler(context => context.SetOutput(folder));

        _ = await tab.Pages.SplitByPageCountCommand.Execute().ToTask(token);
        using var first = PdfDocumentReader.Open(await File.ReadAllBytesAsync(Path.Combine(folder, Parts[0]), token), null);
        using var last = PdfDocumentReader.Open(await File.ReadAllBytesAsync(Path.Combine(folder, Parts[1]), token), null);

        await Assert.That(first.PageCount).IsEqualTo(FilePages);
        await Assert.That(last.PageCount).IsEqualTo(1);
        await Assert.That(tab.PageCount).IsEqualTo(OwnPages);
    }

    /// <summary>Uses the written PDF length to enforce a file size limit.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task SavesThePartsWithinTheFileSizeLimit(CancellationToken token)
    {
        const int Maximum = 1_048_576;
        const int Side = 480;
        const int Rgb = 3;
        const int Images = 2;
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        var creator = new PdfDocumentCreator(new());
        var noise = new byte[Side * Side * Rgb];
        for (var index = 0; index < Images; index++)
        {
            RandomNumberGenerator.Fill(noise);
            var image = creator.AddRaster(new(PdfRasterFormat.Rgb24, Side, Side, noise), PdfImageOptions.Default, token);
            using var page = creator.BeginPage(Side, Side);
            page.DrawImage(image, 0, 0, Side, Side);
            _ = page.Finish();
        }

        using (var page = creator.BeginPage(Side, Side))
        {
            _ = page.Finish();
        }

        await using var source = new MemoryStream();
        _ = await creator.SaveAsync(source, token);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument(BookName, source.ToArray())]);
        var tab = main.SelectedTab!;
        var folder = Path.Combine(test.Directory, PartsFolder);
        _ = Directory.CreateDirectory(folder);
        using var rule = tab.Pages.SplitRuleInteraction.RegisterHandler(static context => context.SetOutput("1"));
        using var choose = tab.Pages.SplitFolderInteraction.RegisterHandler(context => context.SetOutput(folder));

        _ = await tab.Pages.SplitByFileSizeCommand.Execute().ToTask(token);
        var files = new DirectoryInfo(folder).GetFiles();
        await Assert.That(files.Length).IsEqualTo(Images);
        var pages = 0;
        foreach (var file in files)
        {
            using var document = PdfDocumentReader.Open(await File.ReadAllBytesAsync(file.FullName, token), null);
            await Assert.That(file.Length).IsLessThanOrEqualTo(Maximum);
            pages += document.PageCount;
        }

        await Assert.That(pages).IsEqualTo(OwnPages);
    }

    /// <summary>A cancelled progress notification stops the split before any part is written.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task SplitWaitsForProgressBeforeWriting(CancellationToken token)
    {
        using var test = new TestServices();
        using var source = test.Services.Engine.Open(test.CreateDocument(BookName, OwnPages), null);
        var manager = DocumentFeature<IPageManagementSource>.Get(source)!.PageManager;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        var progress = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var split = PageManagementViewModel.WriteSplitAsync(manager, test.Directory, "part", OwnPages, new(1, false), (_, ct) => progress.Task.WaitAsync(ct), cancellation.Token);

        await cancellation.CancelAsync();

        await Assert.That(async () => await split).Throws<OperationCanceledException>();
        await Assert.That(Directory.GetFiles(test.Directory, "part-*.pdf")).IsEmpty();
    }

    /// <summary>Exports every page and isolates pages that exceed the size limit by themselves.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task OversizedPageIsSavedAloneAndSplittingContinues(CancellationToken token)
    {
        const int Maximum = 1_048_576;
        const int Side = 720;
        const int Rgb = 3;
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        var creator = new PdfDocumentCreator(new());
        var noise = new byte[Side * Side * Rgb];
        RandomNumberGenerator.Fill(noise);
        var image = creator.AddRaster(new(PdfRasterFormat.Rgb24, Side, Side, noise), PdfImageOptions.Default, token);
        using (var page = creator.BeginPage(Side, Side))
        {
            _ = page.Finish();
        }

        using (var page = creator.BeginPage(Side, Side))
        {
            page.DrawImage(image, 0, 0, Side, Side);
            _ = page.Finish();
        }

        using (var page = creator.BeginPage(Side, Side))
        {
            _ = page.Finish();
        }

        await using var source = new MemoryStream();
        _ = await creator.SaveAsync(source, token);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument(BookName, source.ToArray())]);
        var tab = main.SelectedTab!;
        var folder = Path.Combine(test.Directory, PartsFolder);
        _ = Directory.CreateDirectory(folder);
        using var rule = tab.Pages.SplitRuleInteraction.RegisterHandler(static context => context.SetOutput("1"));
        using var choose = tab.Pages.SplitFolderInteraction.RegisterHandler(context => context.SetOutput(folder));

        _ = await tab.Pages.SplitByFileSizeCommand.Execute().ToTask(token);

        var files = new DirectoryInfo(folder).GetFiles();
        Array.Sort(files, static (left, right) => string.CompareOrdinal(left.Name, right.Name));
        await Assert.That(files.Length).IsEqualTo(OwnPages);
        await Assert.That(files[0].Length).IsLessThanOrEqualTo(Maximum);
        await Assert.That(files[1].Length).IsGreaterThan(Maximum);
        await Assert.That(files[^1].Length).IsLessThanOrEqualTo(Maximum);
        foreach (var file in files)
        {
            using var part = PdfDocumentReader.Open(await File.ReadAllBytesAsync(file.FullName, token), null);
            await Assert.That(part.PageCount).IsEqualTo(1);
        }

        await Assert.That(tab.Notice).Contains("over the limit");
    }
}
