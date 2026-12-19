// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Settings;
using HyperPdf.ViewModels;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Tests the window's tabs: closing and opening them again, going between them, keeping them for the next start, and the windows it asks for.</summary>
public sealed class MainViewModelTests
{
    /// <summary>The pages of each document.</summary>
    private const int Pages = 3;

    /// <summary>The documents most tests open.</summary>
    private const int Documents = 3;

    /// <summary>Going past the last document gives the first, and before the first gives the last.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task TabsGoRound(CancellationToken token)
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        var paths = OpenAll(test, main);

        _ = await main.NextTabCommand.Execute().ToTask(token);
        var after = main.SelectedTab!.FilePath;
        _ = await main.PreviousTabCommand.Execute().ToTask(token);
        var back = main.SelectedTab!.FilePath;

        await Assert.That(after).IsEqualTo(paths[0]);
        await Assert.That(back).IsEqualTo(paths[^1]);
    }

    /// <summary>Closing the other documents asks first, and they come back together.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task OtherTabsCloseAndComeBackTogether(CancellationToken token)
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        var paths = OpenAll(test, main);
        var asked = new List<string>();
        var answer = false;
        _ = main.ConfirmInteraction.RegisterHandler(context =>
        {
            asked.Add(context.Input.Title);
            context.SetOutput(answer);
        });

        _ = await main.CloseOtherTabsCommand.Execute(main.Tabs[0]).ToTask(token);
        var kept = main.Tabs.Count;
        answer = true;
        _ = await main.CloseOtherTabsCommand.Execute(main.Tabs[0]).ToTask(token);
        var left = main.Tabs.Select(static tab => tab.FilePath).ToArray();
        var canReopen = main.HasClosedTabs;
        _ = await main.ReopenClosedTabCommand.Execute().ToTask(token);

        await Assert.That(asked).IsEquivalentTo(["Close 2 tabs?", "Close 2 tabs?"]);
        await Assert.That(kept).IsEqualTo(Documents);
        await Assert.That(left).IsEquivalentTo([paths[0]]);
        await Assert.That(canReopen).IsTrue();
        await Assert.That(main.Tabs.Count).IsEqualTo(Documents);
        await Assert.That(main.HasClosedTabs).IsFalse();
    }

    /// <summary>Every document closes after asking; one document on its own closes without a question.</summary>
    /// <param name="documents">How many are open.</param>
    /// <param name="questions">How many questions are asked.</param>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(1, 0)]
    [Arguments(2, 1)]
    public async Task EveryTabCloses(int documents, int questions, CancellationToken token)
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        main.Open(Enumerable.Range(0, documents).Select(i => test.CreateDocument($"{i}.pdf", Pages)));
        var asked = 0;
        _ = main.ConfirmInteraction.RegisterHandler(context =>
        {
            asked++;
            context.SetOutput(true);
        });

        _ = await main.CloseAllTabsCommand.Execute().ToTask(token);

        await Assert.That(main.Tabs).IsEmpty();
        await Assert.That(main.SelectedTab).IsNull();
        await Assert.That(asked).IsEqualTo(questions);
    }

    /// <summary>The open documents and the pages they show come back at the next start, leaving out a file that is gone.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task SessionComesBack()
    {
        using var test = new TestServices();
        string[] paths;
        using (var first = new MainViewModel(test.Services))
        {
            paths = OpenAll(test, first);
            first.SelectedTab = first.Tabs[0];
            first.SaveSession();
        }

        File.Delete(paths[1]);
        using var second = new MainViewModel(test.Services);
        second.RestoreSession();
        test.Services.Settings.RestoreSession = false;
        using var third = new MainViewModel(test.Services);
        third.RestoreSession();

        await Assert.That(second.Tabs.Select(static tab => tab.FilePath)).IsEquivalentTo([paths[0], paths[^1]]);
        await Assert.That(second.SelectedTab!.FilePath).IsEqualTo(paths[0]);
        await Assert.That(third.Tabs).IsEmpty();
    }

    /// <summary>A second window leaves the first window's documents as they are kept.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task SecondWindowLeavesTheSession()
    {
        using var test = new TestServices();
        test.Services.Settings.Session.Add(new() { FilePath = "kept.pdf" });
        using var main = new MainViewModel(test.Services) { IsSecondaryWindow = true };
        _ = OpenAll(test, main);

        main.SaveSession();

        await Assert.That(test.Services.Settings.Session.Single().FilePath).IsEqualTo("kept.pdf");
    }

    /// <summary>A folder search result opens its file at the page with the words looked for.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task OpensAtAPageWithTheWords()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        var path = test.CreateDocument("found.pdf", Pages);

        main.OpenAt(path, 1, string.Empty);
        var plain = main.SelectedTab!.Search.IsOpen;
        main.OpenAt(path, 1, OpenPages.Word);

        await Assert.That(plain).IsFalse();
        await Assert.That(main.Tabs.Count).IsEqualTo(1);
        await Assert.That(main.SelectedTab!.Search.Query).IsEqualTo(OpenPages.Word);
        await Assert.That(main.SelectedTab.Search.IsOpen).IsTrue();
    }

    /// <summary>Another window opens on the selected document, or empty when there is none.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task NewWindowShowsTheSelectedDocument(CancellationToken token)
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        var asked = new List<string>();
        _ = main.NewWindowInteraction.RegisterHandler(context =>
        {
            asked.Add(string.Join('|', context.Input.Paths));
            context.SetOutput(RxVoid.Default);
        });

        _ = await main.NewWindowCommand.Execute().ToTask(token);
        var path = test.CreateDocument("window.pdf", Pages);
        main.Open([path]);
        _ = await main.NewWindowCommand.Execute().ToTask(token);

        await Assert.That(asked).IsEquivalentTo([string.Empty, path]);
    }

    /// <summary>Each window the menus ask for is shown with what it works on.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task MenusShowTheirWindows(CancellationToken token)
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("windows.pdf", Pages)]);
        var shown = new List<string>();
        Show(main.ShowPropertiesInteraction, "Properties");
        Show(main.ShowPreferencesInteraction, "Preferences");
        Show(main.ShowLicencesInteraction, "Licences");
        Show(main.BatchActionsInteraction, "Batch actions");
        Show(main.ShowFolderSearchInteraction, "Folder search");

        _ = await main.PropertiesCommand.Execute().ToTask(token);
        _ = await main.PreferencesCommand.Execute().ToTask(token);
        _ = await main.LicencesCommand.Execute().ToTask(token);
        _ = await main.ShowBatchActionsCommand.Execute().ToTask(token);
        _ = await main.SearchFolderCommand.Execute().ToTask(token);

        await Assert.That(shown).IsEquivalentTo(["Properties", "Preferences", "Licences", "Batch actions", "Folder search"]);
        await Assert.That(main.FolderSearch.Folder).IsEqualTo(test.Directory);

        void Show<T>(Interaction<T, RxVoid> interaction, string name) => _ = interaction.RegisterHandler(context =>
        {
            shown.Add(name);
            context.SetOutput(RxVoid.Default);
        });
    }

    /// <summary>The files chosen are opened, and a failure in the app is told on the document shown.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task ChosenFilesOpen(CancellationToken token)
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        var path = test.CreateDocument("chosen.pdf", Pages);
        _ = main.OpenFileInteraction.RegisterHandler(context => context.SetOutput([path]));

        main.ReportFailure("Nothing is open");
        _ = await main.OpenCommand.Execute().ToTask(token);
        main.ReportFailure("It broke");

        await Assert.That(main.SelectedTab!.FilePath).IsEqualTo(path);
        await Assert.That(main.SelectedTab.Notice).IsEqualTo("It broke");
    }

    /// <summary>Files that are not pictures make no PDF, and say so until the message is put away.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task FilesThatAreNotPicturesMakeNoPdf(CancellationToken token)
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        var text = test.CreateDocument("notes.txt", "Not a picture"u8.ToArray());
        string[] chosen = [];
        _ = main.ConvertPicturesInteraction.RegisterHandler(context => context.SetOutput(chosen));
        _ = main.ConvertDestinationInteraction.RegisterHandler(context => context.SetOutput(Path.Combine(test.Directory, "made.pdf")));

        _ = await main.ConvertPicturesCommand.Execute().ToTask(token);
        var before = main.StatusMessage;
        chosen = [text];
        _ = await main.ConvertPicturesCommand.Execute().ToTask(token);
        var after = main.StatusMessage;
        main.DismissStatus();

        await Assert.That(before).IsNull();
        await Assert.That(after).IsEqualTo("None of the chosen files could be read as pictures.");
        await Assert.That(main.StatusMessage).IsNull();
        await Assert.That(main.Tabs).IsEmpty();
    }

    /// <summary>A web address that cannot be reached says so, and opens nothing.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task UnreachableAddressSaysSo()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);

        main.Open(["https://127.0.0.1:1/missing.pdf"]);
        var start = main.StatusMessage;
        _ = await TestWait.UntilAsync(() => main.StatusMessage != start, () => main.StatusMessage ?? "No message");

        await Assert.That(start).IsEqualTo("Downloading 127.0.0.1…");
        await Assert.That(main.StatusMessage).StartsWith("Download failed: ");
        await Assert.That(main.Tabs).IsEmpty();
    }

    /// <summary>Whether the page list follows reading is kept, and a file manager that is missing is told.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task KeepsTheSidebarChoice(CancellationToken token)
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        var follows = !main.SidebarFollowsPage;

        main.SidebarFollowsPage = follows;
        main.SidebarFollowsPage = follows;
        main.Open([test.CreateDocument("folder.pdf", Pages)]);
        _ = await main.ShowInFolderCommand.Execute().ToTask(token);

        await Assert.That(new SettingsStore(Path.Combine(test.Directory, "settings.json")).Load().SidebarFollowsPage).IsEqualTo(follows);
        await Assert.That(main.StatusMessage).IsEqualTo("No file manager is available.");
    }

    /// <summary>Opens the documents most tests use.</summary>
    /// <param name="test">The services.</param>
    /// <param name="main">The window.</param>
    /// <returns>The files, in the order of their tabs.</returns>
    private static string[] OpenAll(TestServices test, MainViewModel main)
    {
        var paths = Enumerable.Range(0, Documents).Select(i => test.CreateDocument($"{i}.pdf", Pages)).ToArray();
        main.Open(paths);
        return main.Tabs.Select(static tab => tab.FilePath).ToArray();
    }
}
