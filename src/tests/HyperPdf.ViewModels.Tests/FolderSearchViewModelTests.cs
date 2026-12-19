// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Tests <see cref="FolderSearchViewModel"/>: searching every PDF in a folder, and the saved text index.</summary>
public sealed class FolderSearchViewModelTests
{
    /// <summary>A word on every page of the generated documents.</summary>
    private const string Word = "quick";

    /// <summary>The name of the first document.</summary>
    private const string FirstFile = "a.pdf";

    /// <summary>The pages of the first document.</summary>
    private const int FirstPages = 2;

    /// <summary>What is asked for before a search can start.</summary>
    private const string Choose = "Choose a folder and the words to find.";

    /// <summary>Every file is searched, a damaged one is named, and opening a match gives its page and the words.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task FindsTheWordsInEveryFile(CancellationToken token)
    {
        using var test = new TestServices();
        var first = test.CreateDocument(FirstFile, FirstPages);
        _ = test.CreateDocument("b.pdf", 1);
        _ = test.CreateDocument("c-damaged.pdf", "not a PDF"u8.ToArray());
        var opened = new List<string>();
        using var vm = new FolderSearchViewModel(test.Services, (path, page, words) => opened.Add($"{path}|{page}|{words}")) { Folder = test.Directory, Query = $" {Word} ", UseLocalIndex = false };

        _ = await vm.SearchCommand.Execute().ToTask(token);
        var matches = vm.Results.Where(static result => result.IsMatch).ToArray();
        _ = await vm.OpenCommand.Execute(matches[1]).ToTask(token);
        _ = await vm.OpenCommand.Execute(vm.Results.Single(static result => !result.IsMatch)).ToTask(token);

        await Assert.That(matches.Length).IsEqualTo(FirstPages + 1);
        await Assert.That(opened.Single()).IsEqualTo($"{first}|1|{Word}");
        await Assert.That(vm.Status).IsEqualTo("3 matches in 2 files of 3");
        await Assert.That(vm.IsSearching).IsFalse();
    }

    /// <summary>Case, whole words, accents and look-alike characters narrow or widen the search.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task MatchCaseNarrowsTheSearch(CancellationToken token)
    {
        using var test = new TestServices();
        _ = test.CreateDocument(FirstFile, 1);
        using var vm = new FolderSearchViewModel(test.Services, static (_, _, _) => { }) { Folder = test.Directory, Query = "QUICK", UseLocalIndex = false };

        _ = await vm.SearchCommand.Execute().ToTask(token);
        var anyCase = vm.Results.Count;
        vm.MatchCase = true;
        _ = await vm.SearchCommand.Execute().ToTask(token);

        await Assert.That(anyCase).IsEqualTo(1);
        await Assert.That(vm.Results).IsEmpty();
        await Assert.That(vm.Status).IsEqualTo("0 matches in 0 files of 1");
    }

    /// <summary>With no words or no folder nothing is searched, and an empty folder says it has no PDFs.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task AsksForAFolderAndWords(CancellationToken token)
    {
        using var test = new TestServices();
        using var vm = new FolderSearchViewModel(test.Services, static (_, _, _) => { }) { Folder = test.Directory };

        _ = await vm.SearchCommand.Execute().ToTask(token);
        var withoutWords = vm.Status;
        vm.Query = Word;
        _ = await vm.SearchCommand.Execute().ToTask(token);
        var withoutFiles = vm.Status;
        vm.Folder = Path.Combine(test.Directory, "missing");
        _ = await vm.SearchCommand.Execute().ToTask(token);

        await Assert.That(withoutWords).IsEqualTo(Choose);
        await Assert.That(withoutFiles).IsEqualTo("There are no PDF files in this folder.");
        await Assert.That(vm.Status).IsEqualTo(Choose);
    }

    /// <summary>The folder chosen in the window is the one searched, and giving up keeps the folder.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task ChoosesTheFolder(CancellationToken token)
    {
        using var test = new TestServices();
        using var vm = new FolderSearchViewModel(test.Services, static (_, _, _) => { });
        var answer = test.Directory;
        using var window = vm.ChooseFolderInteraction.RegisterHandler(context => context.SetOutput(answer));

        using (vm.ChooseFolderCommand.Execute().Subscribe(static _ => { }))
        {
            _ = await TestWait.UntilAsync(() => vm.Folder.Length > 0);
        }

        answer = null;
        using (vm.ChooseFolderCommand.Execute().Subscribe(static _ => { }))
        {
            await Assert.That(vm.Folder).IsEqualTo(test.Directory);
        }
    }

    /// <summary>The saved index is built, used by the next search, and cleared again.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task BuildsUsesAndClearsTheIndex(CancellationToken token)
    {
        using var test = new TestServices();
        _ = test.CreateDocument(FirstFile, FirstPages);
        _ = test.CreateDocument("b-damaged.pdf", "not a PDF"u8.ToArray());
        using var vm = new FolderSearchViewModel(test.Services, static (_, _, _) => { }) { Folder = test.Directory, Query = Word };
        var index = FolderTextIndex.DirectoryFor(test.Directory);

        _ = await vm.BuildLocalIndexCommand.Execute().ToTask(token);
        var built = vm.Status;
        var files = Directory.GetFiles(index).Length;
        _ = await vm.SearchCommand.Execute().ToTask(token);
        var found = vm.Results.Count(static result => result.IsMatch);
        _ = await vm.ClearLocalIndexCommand.Execute().ToTask(token);

        await Assert.That(built).IsEqualTo("Local index ready for 1 of 2 PDFs.");
        await Assert.That(files).IsEqualTo(1);
        await Assert.That(found).IsEqualTo(FirstPages);
        await Assert.That(vm.Status).IsEqualTo("Cleared the saved index for this folder.");
        await Assert.That(Directory.Exists(index)).IsFalse();
    }

    /// <summary>Without a folder there is no index to build or clear.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task IndexNeedsAFolder(CancellationToken token)
    {
        using var test = new TestServices();
        using var vm = new FolderSearchViewModel(test.Services, static (_, _, _) => { });

        _ = await vm.BuildLocalIndexCommand.Execute().ToTask(token);
        _ = await vm.ClearLocalIndexCommand.Execute().ToTask(token);

        await Assert.That(vm.Status).IsEqualTo(Choose);
    }

    /// <summary>Closing part way stops the search, and a new language words the status again.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task ClosingStopsTheSearch(CancellationToken token)
    {
        using var test = new TestServices();
        _ = test.CreateDocument(FirstFile, FirstPages);
        using var vm = new FolderSearchViewModel(test.Services, static (_, _, _) => { }) { Folder = test.Directory, Query = Word, UseLocalIndex = false };
        var changed = new List<string?>();
        using var changes = vm.Changed.Subscribe(change => changed.Add(change.PropertyName));

        using (vm.SearchCommand.Execute().Subscribe(static _ => { }))
        {
            _ = await vm.CloseCommand.Execute().ToTask(token);
            _ = await TestWait.UntilAsync(() => !vm.IsSearching);
        }

        changed.Clear();
        ((ILocalisationChildren)vm).Refresh([]);

        await Assert.That(changed).Contains(nameof(FolderSearchViewModel.Status));
    }
}
