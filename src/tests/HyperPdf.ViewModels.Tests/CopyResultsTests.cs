// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdf.ViewModels.Output;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Tests what the reader is told after a copy is saved, and the files printing leaves behind.</summary>
public sealed class CopyResultsTests
{
    /// <summary>A copy that was not written gives the reason, or plain words when there is none.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task FailedCopyGivesTheReason()
    {
        await Assert.That(CopyResults.Serialized(false, new() { Failure = "Disk full" })).IsEqualTo(new(false, "Disk full"));
        await Assert.That(CopyResults.Serialized(false, new()).Error).IsEqualTo("The document could not be written.");
    }

    /// <summary>A copy that was written says where it is, with anything the save had to warn about.</summary>
    /// <param name="warnings">How many pages have the warning.</param>
    /// <param name="summary">What is said.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(0, "Saved a standard PDF copy to copy.pdf.")]
    [Arguments(1, "Saved a standard PDF copy to copy.pdf.\nTraps are stale.")]
    [Arguments(2, "Saved a standard PDF copy to copy.pdf.\nTraps are stale. The same applies to one other page.")]
    [Arguments(3, "Saved a standard PDF copy to copy.pdf.\nTraps are stale. The same applies to 2 other pages.")]
    public async Task SavedCopySaysWhere(int warnings, string summary)
    {
        var report = new DocumentSaveReport();
        report.TrapNetworkWarnings.AddRange(Enumerable.Repeat("Traps are stale.", warnings));

        var outcome = CopyResults.Serialized(true, report);

        await Assert.That(outcome.Saved).IsTrue();
        await Assert.That(CopyResults.BuildStandardResult("copy.pdf", outcome)).IsEqualTo(summary);
    }

    /// <summary>Printed pages are copied to where the reader chose, nothing happens when the choice was given up, and a failure is told.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task PrintedPagesAreCopied()
    {
        using var pages = await OpenPages.TextAsync(1);
        var folder = Path.GetDirectoryName(pages.Tab.FilePath)!;
        var target = Path.Combine(folder, "printed.pdf");

        var givenUp = PrintedPageFiles.CopyPrinted(pages.Tab, pages.Tab.FilePath, null);
        var copied = PrintedPageFiles.CopyPrinted(pages.Tab, pages.Tab.FilePath, target);
        var failed = PrintedPageFiles.CopyPrinted(pages.Tab, Path.Combine(folder, "gone.pdf"), target);

        await Assert.That(givenUp).IsFalse();
        await Assert.That(copied).IsTrue();
        await Assert.That(File.Exists(target)).IsTrue();
        await Assert.That(failed).IsFalse();
        await Assert.That(pages.Tab.Notice).StartsWith("Could not save: ");
        await Assert.That(PrintedPageFiles.TryDelete(target)).IsTrue();
        await Assert.That(File.Exists(target)).IsFalse();
        await Assert.That(PrintedPageFiles.TryDelete(Path.Combine(folder, "missing", "printed.pdf"))).IsFalse();
    }
}
