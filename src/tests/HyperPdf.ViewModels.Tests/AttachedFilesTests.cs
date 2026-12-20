// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Attachments;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Tests how attached files and portfolios are worded and ordered.</summary>
public sealed class AttachedFilesTests
{
    /// <summary>The place of a file in the portfolio.</summary>
    private const int Place = 4;

    /// <summary>A portfolio says how many files it holds, how they are shown and which it opens at.</summary>
    /// <param name="view">The view the portfolio asks for.</param>
    /// <param name="files">The files it holds.</param>
    /// <param name="first">The file it opens at.</param>
    /// <param name="words">The words.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments("T", 1, null, "PDF portfolio: 1 file, tiles view.")]
    [Arguments("h", 2, "", "PDF portfolio: 2 files, hidden view.")]
    [Arguments("D", 3, "cover.pdf", "PDF portfolio: 3 files, details view. It opens at cover.pdf.")]
    public async Task PortfolioIsWorded(string view, int files, string? first, string words) =>
        await Assert.That(AttachedFiles.DescribePortfolio(new(view, files, first))).IsEqualTo(words);

    /// <summary>A size is given in the unit that reads best.</summary>
    /// <param name="bytes">The size.</param>
    /// <param name="words">The words.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(1, "1 byte")]
    [Arguments(900, "900 bytes")]
    [Arguments(12_288, "12 KB")]
    [Arguments(2_621_440, "2.5 MB")]
    public async Task SizeIsWorded(long bytes, string words) => await Assert.That(AttachedFiles.FormatSize(bytes)).IsEqualTo(words);

    /// <summary>Files the portfolio orders come first, then the others as they are stored.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task PortfolioOrderComesFirst()
    {
        var ordered = new DocumentAttachment(1, "b.txt", 1) { PortfolioOrder = Place };
        var stored = new DocumentAttachment(0, "a.txt", 1);

        await Assert.That(AttachedFiles.PortfolioRank(ordered)).IsEqualTo(Place);
        await Assert.That(AttachedFiles.PortfolioRank(stored)).IsGreaterThan(AttachedFiles.PortfolioRank(ordered));
    }
}
