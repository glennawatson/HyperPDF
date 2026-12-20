// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Xml.Linq;
using HyperPdf.Platform.Linux.Recent;

namespace HyperPdf.Platform.Linux.Tests;

/// <summary>Tests reading and writing the list of recent files that desktop programs share, whatever else is in it.</summary>
public sealed class RecentBookmarksTests
{
    /// <summary>The time written into an entry.</summary>
    private const string Now = "2026-01-01T00:00:00Z";

    /// <summary>The attribute holding when an entry was last changed.</summary>
    private const string Modified = "modified";

    /// <summary>An entry is a PDF by its type or by its file's name.</summary>
    /// <param name="uri">The entry's address.</param>
    /// <param name="type">The entry's type, or <see langword="null"/> when it has none.</param>
    /// <param name="isPdf">Whether it is a PDF.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments("file:///a", "application/pdf", true)]
    [Arguments("file:///a.PDF", null, true)]
    [Arguments("file:///a.txt", "text/plain", false)]
    [Arguments(null, null, false)]
    public async Task PdfsAreKnownByTypeOrName(string? uri, string? type, bool isPdf) => await Assert.That(RecentBookmarks.IsPdf(Entry(uri, type))).IsEqualTo(isPdf);

    /// <summary>Entries for web addresses, missing files and broken addresses are not listed.</summary>
    /// <param name="uri">The entry's address.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments("https://example.com/a.pdf")]
    [Arguments("file:///hyperpdf/missing.pdf")]
    [Arguments("not an address.pdf")]
    public async Task OnlyFilesThatAreThereAreListed(string uri) =>
        await Assert.That(RecentBookmarks.TryCreateRecent(Entry(uri, RecentBookmarks.PdfMimeType), out _)).IsFalse();

    /// <summary>The app counts its own opens, keeps what other programs wrote, and leaves an entry with no details alone.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task CountsItsOwnOpens()
    {
        var application = RecentBookmarks.BookmarkNs + "application";
        var other = new XElement(application, new XAttribute("name", "Other"), new XAttribute("count", "7"));
        var entry = Entry("file:///a.pdf", RecentBookmarks.PdfMimeType);
        entry.Element(RecentBookmarks.InfoElement)!.Element(RecentBookmarks.MetadataElement)!.Add(new XElement(RecentBookmarks.ApplicationsElement, other));
        var bare = new XElement(RecentBookmarks.BookmarkElement);

        RecentBookmarks.UpdateApplication(entry, Now);
        RecentBookmarks.UpdateApplication(entry, Now);
        RecentBookmarks.UpdateApplication(bare, Now);
        var counts = entry.Descendants(application).Select(static app => $"{(string?)app.Attribute("name")} {(string?)app.Attribute("count")}");

        await Assert.That(string.Join(", ", counts)).IsEqualTo("Other 7, HyperPDF 2");
        await Assert.That(bare.HasElements).IsFalse();
    }

    /// <summary>A list that grows too long loses its oldest entries.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task LongListLosesItsOldest()
    {
        const int Most = 500;
        const int Extra = 2;
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var root = RecentBookmarks.CreateDocument().Root!;
        for (var i = Most + Extra - 1; i >= 0; i--)
        {
            root.Add(new XElement(
                RecentBookmarks.BookmarkElement,
                new XAttribute(RecentBookmarks.HrefAttribute, $"file:///{i}"),
                new XAttribute(Modified, start.AddMinutes(i).ToString("O", CultureInfo.InvariantCulture))));
        }

        RecentBookmarks.Trim(root);
        RecentBookmarks.Trim(root);

        await Assert.That(root.Elements().Count()).IsEqualTo(Most);
        await Assert.That(RecentBookmarks.FindBookmark(root, "file:///1")).IsNull();
        await Assert.That(RecentBookmarks.FindBookmark(root, $"file:///{Extra}")).IsNotNull();
    }

    /// <summary>A list that is missing or damaged is empty, and opening a file starts a new one.</summary>
    /// <param name="content">What the file holds, or <see langword="null"/> when there is none.</param>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(null)]
    [Arguments("<xbel")]
    [Arguments("<other/>")]
    public async Task DamagedListStartsAgain(string? content, CancellationToken token)
    {
        var folder = Directory.CreateTempSubdirectory("hyperpdf-recent-");
        try
        {
            var file = Path.Combine(folder.FullName, "lists", "recently-used.xbel");
            var document = Path.Combine(folder.FullName, "a.pdf");
            await File.WriteAllTextAsync(document, "%PDF-1.7", token);
            if (content is not null)
            {
                _ = Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                await File.WriteAllTextAsync(file, content, token);
            }

            var store = new XbelRecentDocumentStore(file, TimeProvider.System);
            var before = store.GetRecent(1).Count;
            store.Remove(document);
            store.Clear();
            store.Add(document);

            await Assert.That(before).IsEqualTo(0);
            await Assert.That(store.GetRecent(1).Single().FilePath).IsEqualTo(document);
            await Assert.That(store.GetRecent(0)).IsEmpty();
        }
        finally
        {
            folder.Delete(true);
        }
    }

    /// <summary>Makes an entry of the list.</summary>
    /// <param name="uri">Its address, or <see langword="null"/> for none.</param>
    /// <param name="mime">Its type, or <see langword="null"/> for none.</param>
    /// <returns>The entry.</returns>
    private static XElement Entry(string? uri, string? mime) => new(
        RecentBookmarks.BookmarkElement,
        uri is null ? null : new XAttribute(RecentBookmarks.HrefAttribute, uri),
        new XAttribute(Modified, Now),
        new XElement(
            RecentBookmarks.InfoElement,
            new XElement(RecentBookmarks.MetadataElement, mime is null ? null : new XElement(RecentBookmarks.MimeTypeElement, new XAttribute("type", mime)))));
}
