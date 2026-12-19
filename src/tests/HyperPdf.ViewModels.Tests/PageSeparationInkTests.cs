// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.TestAssets;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks that the inks of a colour separated page can be chosen to show the page that holds each.</summary>
public sealed class PageSeparationInkTests
{
    /// <summary>The place of the second ink among the inks of the page.</summary>
    private const int SecondInk = 1;

    /// <summary>Choosing an ink selects it, which asks the tab to show the page that holds it.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ChoosingAnInkShowsItsPage()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("inks.pdf", SeparationPdf.CreatePreseparated())]);
        var tab = main.SelectedTab!;
        var inks = tab.Separations;

        await Assert.That(inks.HasSeparations).IsTrue();
        await Assert.That(inks.Colorants.Count).IsGreaterThan(SecondInk);

        inks.SelectedIndex = SecondInk;

        await Assert.That(await TestWait.UntilAsync(() => tab.CurrentPageIndex == SecondInk)).IsTrue();
    }
}
