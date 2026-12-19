// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Attachments;
using HyperPdf.Core.Documents;
using HyperPdf.ViewModels.Services;
using HyperPdfLibrary.Document;

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>Sorts, words, attaches and saves the files in a document.</summary>
internal static class AttachedFiles
{
    /// <summary>Bytes in a megabyte.</summary>
    private const double Megabyte = AttachmentsViewModel.Kilobyte * AttachmentsViewModel.Kilobyte;

    /// <summary>Describes a portfolio in words.</summary>
    /// <param name="portfolio">The portfolio.</param>
    /// <returns>The description.</returns>
    internal static string DescribePortfolio(PortfolioSummary portfolio)
    {
        ArgumentNullException.ThrowIfNull(portfolio);
        var view = portfolio.View.ToUpperInvariant() switch
        {
            "T" => UiText.Get("tiles"),
            "H" => UiText.Get("hidden"),
            _ => UiText.Get("details"),
        };
        var files = portfolio.FileCount == 1 ? UiText.Get("1 file") : UiText.Format("{0} files", portfolio.FileCount);
        var first = string.IsNullOrEmpty(portfolio.InitialFile) ? string.Empty : UiText.Format(" It opens at {0}.", portfolio.InitialFile);
        return UiText.Format("PDF portfolio: {0}, {1} view.{2}", files, view, first);
    }

    /// <summary>Describes a file size in words, for example "12 KB".</summary>
    /// <param name="bytes">The size in bytes.</param>
    /// <returns>The description.</returns>
    internal static string FormatSize(long bytes) => bytes switch
    {
        1 => UiText.Get("1 byte"),
        < (long)AttachmentsViewModel.Kilobyte => UiText.Format("{0} bytes", bytes),
        < (long)Megabyte => UiText.Format("{0:0} KB", bytes / AttachmentsViewModel.Kilobyte),
        _ => UiText.Format("{0:0.0} MB", bytes / Megabyte),
    };

    /// <summary>Gets the place a file takes in the list: the portfolio's order, then the files it does not describe in their own order.</summary>
    /// <param name="attachment">The file.</param>
    /// <returns>The rank, which is the portfolio order when the file has one and a larger number otherwise.</returns>
    internal static long PortfolioRank(DocumentAttachment attachment) =>
        attachment.PortfolioOrder >= 0 ? attachment.PortfolioOrder : (long)int.MaxValue + attachment.Index;

    /// <summary>Reads each file and attaches it.</summary>
    /// <param name="library">The library document.</param>
    /// <param name="paths">The files.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The number of files attached.</returns>
    internal static async Task<int> AttachAllAsync(PdfDocument library, string[] paths, CancellationToken cancellationToken)
    {
        var added = 0;
        foreach (var path in paths)
        {
            var bytes = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
            var name = Path.GetFileName(path);
            var result = await LibraryEdit.RunAsync(library, (document, token) => AttachmentEdits.AddAsync(document, name, bytes, token), cancellationToken).ConfigureAwait(false);
            if (result.Succeeded)
            {
                added++;
            }
        }

        return added;
    }

    /// <summary>Extracts an embedded file into a new file.</summary>
    /// <param name="source">The document's attachments.</param>
    /// <param name="index">The attachment.</param>
    /// <param name="path">Where to write it.</param>
    /// <returns><see langword="true"/> when written.</returns>
    internal static bool WriteFile(IAttachmentSource source, int index, string path)
    {
        using var stream = File.Create(path);
        return source.SaveAttachment(index, stream);
    }
}
