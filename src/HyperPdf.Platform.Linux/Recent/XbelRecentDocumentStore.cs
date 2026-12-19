// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using HyperPdf.Core;
using HyperPdf.Core.Diagnostics;
using HyperPdf.Core.Platform;

namespace HyperPdf.Platform.Linux.Recent;

/// <summary>
/// Reads and writes the freedesktop.org <c>recently-used.xbel</c> file. KDE (Dolphin's Recent Files, the application
/// launcher) and GTK applications share it, so documents opened here show up across the desktop.
/// </summary>
[DebuggerDisplay("XbelRecentDocumentStore: {FilePath}")]
public sealed class XbelRecentDocumentStore : IRecentDocumentStore
{
    /// <summary>The XBEL timestamp format.</summary>
    private const string TimestampFormat = "yyyy-MM-ddTHH:mm:ss.ffffffZ";

    /// <summary>The <c>added</c> attribute.</summary>
    private static readonly XName AddedAttribute = "added";

    /// <summary>Supplies the current time.</summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>Initializes a new instance of the <see cref="XbelRecentDocumentStore"/> class at the default location.</summary>
    public XbelRecentDocumentStore()
        : this(Path.Combine(XdgDirectories.DataHome, "recently-used.xbel"), TimeProvider.System)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="XbelRecentDocumentStore"/> class.</summary>
    /// <param name="filePath">The XBEL file.</param>
    /// <param name="timeProvider">Supplies the current time.</param>
    public XbelRecentDocumentStore(string filePath, TimeProvider timeProvider)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);
        ArgumentNullException.ThrowIfNull(timeProvider);
        FilePath = filePath;
        _timeProvider = timeProvider;
    }

    /// <summary>Gets the XBEL file path.</summary>
    public string FilePath { get; }

    /// <inheritdoc/>
    public List<RecentDocument> GetRecent(int maxCount)
    {
        var root = Load()?.Root;
        if (root is null)
        {
            return [];
        }

        var results = new List<RecentDocument>();
        foreach (var bookmark in root.Elements(RecentBookmarks.BookmarkElement))
        {
            if (RecentBookmarks.TryCreateRecent(bookmark, out var recent))
            {
                results.Add(recent);
            }
        }

        results.Sort(static (a, b) => b.Visited.CompareTo(a.Visited));
        if (results.Count > maxCount)
        {
            results.RemoveRange(maxCount, results.Count - maxCount);
        }

        return results;
    }

    /// <inheritdoc/>
    public void Add(string filePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);
        var uri = new Uri(Path.GetFullPath(filePath)).AbsoluteUri;
        var now = _timeProvider.GetUtcNow().ToString(TimestampFormat, CultureInfo.InvariantCulture);
        var document = Load() ?? RecentBookmarks.CreateDocument();
        var root = Required.Value(document.Root);

        var bookmark = RecentBookmarks.FindBookmark(root, uri);
        if (bookmark is null)
        {
            bookmark = new(
                RecentBookmarks.BookmarkElement,
                new XAttribute(RecentBookmarks.HrefAttribute, uri),
                new XAttribute(AddedAttribute, now),
                new XElement(
                    RecentBookmarks.InfoElement,
                    new XElement(
                        RecentBookmarks.MetadataElement,
                        new XAttribute("owner", "http://freedesktop.org"),
                        new XElement(RecentBookmarks.MimeTypeElement, new XAttribute("type", RecentBookmarks.PdfMimeType)),
                        new XElement(RecentBookmarks.ApplicationsElement))));
            root.Add(bookmark);
        }

        bookmark.SetAttributeValue(RecentBookmarks.ModifiedAttribute, now);
        bookmark.SetAttributeValue(RecentBookmarks.VisitedAttribute, now);
        RecentBookmarks.UpdateApplication(bookmark, now);
        RecentBookmarks.Trim(root);
        Save(document);
    }

    /// <inheritdoc/>
    public void Remove(string filePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);
        var document = Load();
        var root = document?.Root;
        if (root is null)
        {
            return;
        }

        var uri = new Uri(Path.GetFullPath(filePath)).AbsoluteUri;
        var bookmark = RecentBookmarks.FindBookmark(root, uri);
        if (bookmark is null || !RecentBookmarks.IsPdf(bookmark))
        {
            return;
        }

        bookmark.Remove();
        Save(Required.Value(document));
    }

    /// <inheritdoc/>
    public void Clear()
    {
        var document = Load();
        var root = document?.Root;
        if (root is null)
        {
            return;
        }

        var changed = false;
        var bookmarks = new List<XElement>(root.Elements(RecentBookmarks.BookmarkElement));
        foreach (var bookmark in bookmarks)
        {
            if (!RecentBookmarks.IsPdf(bookmark))
            {
                continue;
            }

            bookmark.Remove();
            changed = true;
        }

        if (!changed)
        {
            return;
        }

        Save(Required.Value(document));
    }

    /// <summary>Loads the file without resolving external entities.</summary>
    /// <returns>The document, or <see langword="null"/> when missing or invalid.</returns>
    private XDocument? Load()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return null;
            }

            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using var reader = XmlReader.Create(FilePath, settings);
            var document = XDocument.Load(reader);
            return document.Root?.Name.LocalName == "xbel" ? document : null;
        }
        catch (XmlException)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Writes the file atomically.</summary>
    /// <param name="document">The document.</param>
    private void Save(XDocument document)
    {
        try
        {
            var directory = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(directory))
            {
                _ = Directory.CreateDirectory(directory);
            }

            var temp = $"{FilePath}.{Environment.ProcessId}.tmp";
            using (var writer = XmlWriter.Create(temp, new() { Indent = true, IndentChars = "  " }))
            {
                document.Save(writer);
            }

            File.Move(temp, FilePath, true);
        }
        catch (IOException ex)
        {
            AppLog.Warning(ex, $"Could not update {FilePath}.");
        }
        catch (UnauthorizedAccessException ex)
        {
            AppLog.Warning(ex, $"Could not update {FilePath}.");
        }
    }
}
