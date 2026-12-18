// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdf.ViewModels.Markup;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks the line each differing page gets in the comparison, and the jump to it.</summary>
public sealed class ComparedPageLineTests
{
    /// <summary>The share of a page that looks different, as half.</summary>
    private const double Half = 0.5;

    /// <summary>The pages of the test document.</summary>
    private const int Pages = 4;

    /// <summary>A page past the end of the test document.</summary>
    private const int PastTheEnd = 99;

    /// <summary>Verifies that each kind of difference is put in the words that fit it.</summary>
    /// <param name="kind">How the page changed.</param>
    /// <param name="added">The words added.</param>
    /// <param name="removed">The words removed.</param>
    /// <param name="rotated">Whether the page's rotation changed.</param>
    /// <param name="expected">The line that is shown.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(DocumentPageChangeKind.Inserted, 1, 0, false, "Page 1: inserted in the other document (1 words added). Press to go to it.")]
    [Arguments(DocumentPageChangeKind.Inserted, 0, 0, false, "Page 1: inserted in the other document. Press to go to it.")]
    [Arguments(DocumentPageChangeKind.Deleted, 0, 1, false, "Page 1: removed from the other document (1 words removed). Press to go to it.")]
    [Arguments(DocumentPageChangeKind.Deleted, 0, 0, false, "Page 1: removed from the other document. Press to go to it.")]
    [Arguments(DocumentPageChangeKind.Moved, 0, 0, false, "Page 1: moved to page 1 in the other document. Press to go to it.")]
    [Arguments(DocumentPageChangeKind.Changed, 0, 0, true, "Page 1: rotated in the other document. Press to go to it.")]
    [Arguments(DocumentPageChangeKind.Changed, 1, 1, false, "Page 1: 1 words added, 1 words removed. Press to go to it.")]
    public async Task Describe_Difference_IsPutInTheWordsThatFitIt(DocumentPageChangeKind kind, int added, int removed, bool rotated, string expected)
    {
        var page = new ComparedPage(0, added, removed) { Kind = kind, OtherPage = 0, RotationChanged = rotated };

        await Assert.That(CompareViewModel.Describe(page)).IsEqualTo(expected);
    }

    /// <summary>Verifies that a page whose words are the same but looks different says how much of it looks different.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Describe_SameWordsButDifferentLook_SaysHowMuchLooksDifferent()
    {
        var page = new ComparedPage(0, 0, 0) { Kind = DocumentPageChangeKind.Changed, LookChange = Half };

        await Assert.That(CompareViewModel.Describe(page)).IsEqualTo("Page 1: the words are the same, but 50% of the page looks different. Press to go to it.");
    }

    /// <summary>Verifies that a missing page is a mistake in the caller.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Describe_NoPage_Throws() =>
        await Assert.That(static () => CompareViewModel.Describe(null!)).Throws<ArgumentNullException>();

    /// <summary>Verifies that going to a differing page shows that page, and a page past the end shows the last one.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task GoTo_DifferingPage_ShowsItsPage()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("compare-goto.pdf", Pages)]);
        var tab = main.SelectedTab!;

        tab.Pages.Compare.GoTo(new(1, 0, 0));
        var second = tab.Destination.PageIndex;
        tab.Pages.Compare.GoTo(new(PastTheEnd, 0, 0));

        await Assert.That(second).IsEqualTo(1);
        await Assert.That(tab.Destination.PageIndex).IsEqualTo(Pages - 1);
        await Assert.That(() => tab.Pages.Compare.GoTo(null!)).Throws<ArgumentNullException>();
    }
}
