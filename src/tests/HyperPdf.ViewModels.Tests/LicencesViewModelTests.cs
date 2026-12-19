// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Licences;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Tests <see cref="LicencesViewModel"/>: the list, its search and what is shown of the chosen component.</summary>
public sealed class LicencesViewModelTests
{
    /// <summary>The application version shown.</summary>
    private const string Version = "9.8.7";

    /// <summary>The name of this application's own entry.</summary>
    private const string Application = "HyperPDF";

    /// <summary>The name of a component from a package.</summary>
    private const string Toolkit = "Toolkit";

    /// <summary>The notices shown.</summary>
    private const string Sample = """
        # Third-party notices

        ## MIT

        ### HyperPDF
        - Origin: This application
        - Copyright: Copyright (c) 2026 Glenn Watson

        ````text
        MIT License
        ````

        ### Toolkit
        - Version: 12.0.0
        - Origin: NuGet package
        - Link: https://example.com

        ````text
        Toolkit licence.
        ````

        ## Apache-2.0

        ### Voice
        - Origin: Downloaded when you turn this on

        ````text
        Apache text.
        ````
        """;

    /// <summary>The window opens on this application's own licence, with its version and copyright.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task OpensOnThisApplication()
    {
        using var vm = Create();

        await Assert.That(vm.Nodes.Select(static node => node.Title).ToArray()).IsEquivalentTo(["MIT (2)", "Apache-2.0 (1)"]);
        await Assert.That(vm.SelectedNode?.Title).IsEqualTo($"{Application} {Version}");
        await Assert.That(vm.DetailTitle).IsEqualTo(Application);
        await Assert.That(vm.Details).IsEqualTo($"Licence: MIT\nVersion: {Version}\nComes from: This application\nCopyright: Copyright (c) 2026 Glenn Watson");
        await Assert.That(vm.LicenceText).Contains("MIT License");
        await Assert.That(vm.Summary).IsEqualTo("3 components");
        await Assert.That(vm.VersionHeading).IsEqualTo($"Version {Version}");
    }

    /// <summary>The window's own version comes from the app, without the commit it was built from.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ReadsTheAppVersionWithoutTheCommit()
    {
        using var vm = new LicencesViewModel(NoticeDocument.Parse(Sample));

        await Assert.That(vm.Version).IsNotEmpty();
        await Assert.That(vm.Version).DoesNotContain("+");
    }

    /// <summary>With no version to show, the heading is just the app's name.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task HeadingNamesTheAppWithoutAVersion()
    {
        using var vm = new LicencesViewModel(NoticeDocument.Parse(Sample), string.Empty);

        await Assert.That(vm.VersionHeading).IsEqualTo(Application);
        await Assert.That(vm.SelectedNode?.Title).IsEqualTo(Application);
    }

    /// <summary>Every word typed must be found in a component's name, version, licence, origin or copyright.</summary>
    /// <param name="search">The words typed.</param>
    /// <param name="names">The components left, joined with commas.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments("toolkit", Toolkit)]
    [Arguments("12.0", Toolkit)]
    [Arguments("apache", "Voice")]
    [Arguments("nuget mit", Toolkit)]
    [Arguments("glenn", Application)]
    [Arguments("  ", "HyperPDF,Toolkit,Voice")]
    public async Task SearchNarrowsTheComponents(string search, string names)
    {
        using var vm = Create();

        vm.Search = search;

        await Assert.That(string.Join(',', vm.Nodes.SelectMany(static node => node.Children).Select(static node => node.Entry!.Name))).IsEqualTo(names);
    }

    /// <summary>The chosen component stays chosen while it matches, and the first match is chosen once it does not.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task SearchKeepsTheChosenComponent()
    {
        using var vm = Create();
        vm.SelectedNode = vm.Nodes[0].Children[1];

        vm.Search = "mit";
        var kept = vm.DetailTitle;
        var details = vm.Details;
        vm.Search = "voice";

        await Assert.That(kept).IsEqualTo(Toolkit);
        await Assert.That(details).EndsWith("\nLink: https://example.com");
        await Assert.That(vm.DetailTitle).IsEqualTo("Voice");
        await Assert.That(vm.Summary).IsEqualTo("1 component");
    }

    /// <summary>A search that finds nothing says so and asks for a component.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task SearchThatFindsNothingSaysSo()
    {
        using var vm = Create();

        vm.Search = "zebra";

        await Assert.That(vm.Summary).IsEqualTo(LicencesViewModel.NothingFound);
        await Assert.That(vm.SelectedNode).IsNull();
        await Assert.That(vm.DetailTitle).IsEmpty();
        await Assert.That(vm.Details).IsEmpty();
        await Assert.That(vm.LicenceText).IsEqualTo("Choose a component to read its licence.");
    }

    /// <summary>Choosing a licence heading counts the components below it.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task HeadingCountsItsComponents()
    {
        using var vm = Create();

        vm.SelectedNode = vm.Nodes[0];

        await Assert.That(vm.DetailTitle).IsEqualTo("MIT (2)");
        await Assert.That(vm.Details).IsEqualTo("2 components use this licence.");
    }

    /// <summary>Copy puts the chosen licence on the clipboard and says so; a heading has nothing to copy.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task CopiesTheChosenLicence()
    {
        using var vm = Create();
        var copied = new List<string>();
        using var clipboard = vm.CopyInteraction.RegisterHandler(context =>
        {
            copied.Add(context.Input);
            context.SetOutput(default);
        });

        vm.SelectedNode = vm.Nodes[0];
        _ = await vm.CopyCommand.Execute().ToTask();
        var nothing = copied.Count;
        vm.SelectedNode = vm.Nodes[0].Children[1];
        _ = await vm.CopyCommand.Execute().ToTask();

        await Assert.That(nothing).IsEqualTo(0);
        await Assert.That(copied.Single()).IsEqualTo("Toolkit licence.");
        await Assert.That(vm.Status).IsEqualTo("Copied the licence text.");
    }

    /// <summary>Closing ends the close command, and a change of language asks for the worded lines again.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task RefreshesTheWordedLinesForANewLanguage()
    {
        using var vm = Create();
        var changed = new List<string?>();
        using var changes = vm.Changed.Subscribe(change => changed.Add(change.PropertyName));

        ((ILocalisationChildren)vm).Refresh([]);
        _ = await vm.CloseCommand.Execute().ToTask();

        await Assert.That(changed).Contains(nameof(LicencesViewModel.Summary));
        await Assert.That(changed).Contains(nameof(LicencesViewModel.VersionHeading));
    }

    /// <summary>Makes the window's view model over the sample.</summary>
    /// <returns>The view model.</returns>
    private static LicencesViewModel Create() => new(NoticeDocument.Parse(Sample), Version);
}
