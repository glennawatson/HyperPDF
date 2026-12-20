// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdf.ViewModels.Viewing;
using HyperPdfLibrary;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Tests where shuffled pages land, and what the reader is told about an edit.</summary>
public sealed class PageEditsTests
{
    /// <summary>The pages of a file go between the document's own, and any left over follow at the end.</summary>
    /// <param name="own">The document's pages.</param>
    /// <param name="added">The file's pages.</param>
    /// <param name="places">Where the file's pages land.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(3, 2, "1 3")]
    [Arguments(2, 4, "1 3 4 5")]
    [Arguments(2, 0, "")]
    public async Task ShuffledPagesTakeTurns(int own, int added, string places) =>
        await Assert.That(string.Join(' ', PageEdits.ShuffledIn(own, added))).IsEqualTo(places);

    /// <summary>The same pages chosen again are no change.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task SamePagesAreNoChange()
    {
        await Assert.That(PageEdits.SameIndexes([0, 1], [0, 1])).IsTrue();
        await Assert.That(PageEdits.SameIndexes([0, 1], [1, 0])).IsFalse();
        await Assert.That(PageEdits.SameIndexes([0, 1], [0])).IsFalse();
    }

    /// <summary>An edit that leaves a page's traps out of date says so.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task StaleTrapsAreTold()
    {
        const string Warning = "Traps are stale.";
        var report = new PageEditReport();
        var nothing = PageEdits.CopyNotice(report);
        report.TrapNetworkWarnings.Add(Warning);

        await Assert.That(nothing).IsNull();
        await Assert.That(PageEdits.CopyNotice(report)).IsEqualTo(Warning);
    }

    /// <summary>Trouble with the file is told to the reader; a fault in the app is not hidden.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task OnlyFileTroubleIsExpected()
    {
        Exception[] expected =
        [
            new PdfException(), new InvalidDataException(), new IOException(), new UnauthorizedAccessException(), new NotSupportedException(),
            new InvalidOperationException(), new ArgumentOutOfRangeException(nameof(expected)),
        ];

        await Assert.That(Array.TrueForAll(expected, PageEdits.IsExpectedFailure)).IsTrue();
        await Assert.That(PageEdits.IsExpectedFailure(new InvalidCastException())).IsFalse();
    }
}
