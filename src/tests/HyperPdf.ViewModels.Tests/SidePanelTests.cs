// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Settings;
using HyperPdf.ViewModels.Sidebar;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks that the window has one side panel, the same whichever document is on screen.</summary>
public sealed class SidePanelTests
{
    /// <summary>A width the reader drags the panel to.</summary>
    private const double Dragged = 321;

    /// <summary>The settings file of the test services.</summary>
    private const string SettingsFile = "settings.json";

    /// <summary>Verifies that the list chosen, and hiding the panel, carry over to the next document and back.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Panel_IsTheSameInEveryTab()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await OpenTwoAsync(test, main);
        var first = main.Tabs[0];
        var second = main.Tabs[1];

        second.SidebarMode = SidebarMode.Outline;
        second.SidebarVisible = true;
        main.SelectedTab = first;
        var carried = first.SidebarMode;
        var shown = first.SidebarVisible;
        first.SidebarMode = SidebarMode.Annotations;
        first.SidebarVisible = false;
        main.SelectedTab = second;

        await Assert.That(carried).IsEqualTo(SidebarMode.Outline);
        await Assert.That(shown).IsTrue();
        await Assert.That(second.SidebarMode).IsEqualTo(SidebarMode.Annotations);
        await Assert.That(second.SidebarVisible).IsFalse();
    }

    /// <summary>Verifies that a document without the list chosen shows its pages, and that the choice is still there for the others.</summary>
    /// <param name="mode">A list the generated documents have nothing for.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(SidebarMode.Layers)]
    [Arguments(SidebarMode.Parts)]
    [Arguments(SidebarMode.Media)]
    public async Task DocumentWithoutTheList_ShowsItsPages_AndTheChoiceStays(SidebarMode mode)
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await OpenTwoAsync(test, main);
        test.Services.SidePanel.IsShown = true;

        test.Services.SidePanel.Mode = mode;
        var onScreen = main.SelectedTab!.SidebarMode;
        main.SelectedTab = main.Tabs[0];

        await Assert.That(onScreen).IsEqualTo(SidebarMode.Thumbnails);
        await Assert.That(main.SelectedTab.SidebarMode).IsEqualTo(SidebarMode.Thumbnails);
        await Assert.That(main.SelectedTab.SidebarVisible).IsTrue();
        await Assert.That(test.Services.SidePanel.Mode).IsEqualTo(mode);
    }

    /// <summary>Verifies that reading and presenting put the panel away for that document only, and give it back after.</summary>
    /// <param name="presenting">Whether the document is presented rather than read.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ReadingAndPresenting_PutThePanelAwayForOneDocument(bool presenting)
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await OpenTwoAsync(test, main);
        var read = main.SelectedTab!;
        test.Services.SidePanel.IsShown = true;

        Switch(read, presenting, true);
        var away = read.SidebarVisible;
        main.SelectedTab = main.Tabs[0];
        var other = main.SelectedTab.SidebarVisible;
        main.SelectedTab = read;
        var still = read.SidebarVisible;
        Switch(read, presenting, false);

        await Assert.That(away).IsFalse();
        await Assert.That(other).IsTrue();
        await Assert.That(still).IsFalse();
        await Assert.That(read.SidebarVisible).IsTrue();
        await Assert.That(test.Services.SidePanel.IsShown).IsTrue();
    }

    /// <summary>Verifies that the panel's width, whether it shows and whether its pages follow reading are kept for the next start.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Choices_AreKept()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await OpenTwoAsync(test, main);
        var untouched = test.Services.SidePanel.Width;
        main.SelectedTab!.SidebarVisible = false;
        main.SelectedTab.SidePanel.Width = Dragged;
        var follows = test.Services.SidePanel.FollowsPage;
        _ = await test.Services.SidePanel.ToggleFollowPageCommand.Execute().ToTask();

        main.SaveSession();
        var saved = new SettingsStore(Path.Combine(test.Directory, SettingsFile)).Load();

        await Assert.That(untouched).IsNaN();
        await Assert.That(saved.SidebarWidth).IsEqualTo(Dragged);
        await Assert.That(saved.ShowSidebar).IsFalse();
        await Assert.That(follows).IsTrue();
        await Assert.That(saved.SidebarFollowsPage).IsFalse();
    }

    /// <summary>Reads or presents a document, or stops.</summary>
    /// <param name="tab">The document's tab.</param>
    /// <param name="presenting">Whether to present it rather than read it.</param>
    /// <param name="on">Whether to start.</param>
    private static void Switch(DocumentTabViewModel tab, bool presenting, bool on)
    {
        if (presenting)
        {
            tab.SetPresenting(on);
            return;
        }

        tab.SetReading(on);
    }

    /// <summary>Opens two documents, the second on screen.</summary>
    /// <param name="test">The services.</param>
    /// <param name="main">The window.</param>
    /// <returns>A task that ends once both are read.</returns>
    private static async Task OpenTwoAsync(TestServices test, MainViewModel main)
    {
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("first.pdf", 1)]);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("second.pdf", 1)]);
    }
}
