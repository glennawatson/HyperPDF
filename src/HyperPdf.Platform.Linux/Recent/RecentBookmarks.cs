// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Xml.Linq;
using HyperPdf.Core.Platform;

namespace HyperPdf.Platform.Linux.Recent;

/// <summary>Reads and writes the desktop's list of recent documents.</summary>
internal static class RecentBookmarks
{
    /// <summary>The PDF MIME type.</summary>
    internal const string PdfMimeType = "application/pdf";

    /// <summary>The bookmark extension namespace.</summary>
    internal static readonly XNamespace BookmarkNs = "http://www.freedesktop.org/standards/desktop-bookmarks";

    /// <summary>The shared MIME info namespace.</summary>
    internal static readonly XNamespace MimeNs = "http://www.freedesktop.org/standards/shared-mime-info";

    /// <summary>The <c>bookmark</c> element.</summary>
    internal static readonly XName BookmarkElement = "bookmark";

    /// <summary>The <c>info</c> element.</summary>
    internal static readonly XName InfoElement = "info";

    /// <summary>The <c>metadata</c> element.</summary>
    internal static readonly XName MetadataElement = "metadata";

    /// <summary>The <c>bookmark:applications</c> element.</summary>
    internal static readonly XName ApplicationsElement = BookmarkNs + "applications";

    /// <summary>The <c>mime:mime-type</c> element.</summary>
    internal static readonly XName MimeTypeElement = MimeNs + "mime-type";

    /// <summary>The <c>href</c> attribute.</summary>
    internal static readonly XName HrefAttribute = "href";

    /// <summary>The <c>modified</c> attribute.</summary>
    internal static readonly XName ModifiedAttribute = "modified";

    /// <summary>The <c>visited</c> attribute.</summary>
    internal static readonly XName VisitedAttribute = "visited";

    /// <summary>The application name recorded in bookmarks.</summary>
    private const string ApplicationName = "HyperPDF";

    /// <summary>The maximum number of bookmarks kept in the file.</summary>
    private const int MaxBookmarks = 500;

    /// <summary>The <c>bookmark:application</c> element.</summary>
    private static readonly XName ApplicationElement = BookmarkNs + "application";

    /// <summary>The <c>count</c> attribute.</summary>
    private static readonly XName CountAttribute = "count";

    /// <summary>The <c>name</c> attribute.</summary>
    private static readonly XName NameAttribute = "name";

    /// <summary>Creates a recent document entry from a bookmark when it is an existing local PDF.</summary>
    /// <param name="bookmark">The bookmark.</param>
    /// <param name="recent">The entry.</param>
    /// <returns><see langword="true"/> when the bookmark describes an existing local PDF.</returns>
    internal static bool TryCreateRecent(XElement bookmark, [NotNullWhen(true)] out RecentDocument? recent)
    {
        recent = null;
        if (!IsPdf(bookmark) || !TryGetLocalPath(bookmark, out var path) || !File.Exists(path))
        {
            return false;
        }

        var visited = (string?)bookmark.Attribute(VisitedAttribute) ?? (string?)bookmark.Attribute(ModifiedAttribute);
        recent = new(path, ParseDate(visited));
        return true;
    }

    /// <summary>Finds the bookmark for a URI.</summary>
    /// <param name="root">The root element.</param>
    /// <param name="uri">The URI.</param>
    /// <returns>The bookmark, if present.</returns>
    internal static XElement? FindBookmark(XElement root, string uri)
    {
        foreach (var candidate in root.Elements(BookmarkElement))
        {
            if (string.Equals((string?)candidate.Attribute(HrefAttribute), uri, StringComparison.Ordinal))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>Records this application in a bookmark, incrementing its use count.</summary>
    /// <param name="bookmark">The bookmark.</param>
    /// <param name="now">The timestamp.</param>
    internal static void UpdateApplication(XElement bookmark, string now)
    {
        var metadata = bookmark.Element(InfoElement)?.Element(MetadataElement);
        if (metadata is null)
        {
            return;
        }

        var applications = metadata.Element(ApplicationsElement);
        if (applications is null)
        {
            applications = new(ApplicationsElement);
            metadata.Add(applications);
        }

        var application = FindApplication(applications);
        if (application is null)
        {
            application = new(ApplicationElement, new XAttribute(NameAttribute, ApplicationName), new XAttribute("exec", "'hyperpdf %u'"), new XAttribute(CountAttribute, "0"));
            applications.Add(application);
        }

        _ = int.TryParse((string?)application.Attribute(CountAttribute), NumberStyles.None, CultureInfo.InvariantCulture, out var count);
        application.SetAttributeValue(CountAttribute, (count + 1).ToString(CultureInfo.InvariantCulture));
        application.SetAttributeValue(ModifiedAttribute, now);
    }

    /// <summary>Determines whether a bookmark describes a PDF.</summary>
    /// <param name="bookmark">The bookmark.</param>
    /// <returns><see langword="true"/> for PDFs.</returns>
    internal static bool IsPdf(XElement bookmark)
    {
        var mime = (string?)bookmark.Element(InfoElement)?.Element(MetadataElement)?.Element(MimeTypeElement)?.Attribute("type");
        if (string.Equals(mime, PdfMimeType, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var uri = (string?)bookmark.Attribute(HrefAttribute);
        return uri?.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) == true;
    }

    /// <summary>Removes the oldest bookmarks beyond the limit.</summary>
    /// <param name="root">The root element.</param>
    internal static void Trim(XElement root)
    {
        var bookmarks = new List<XElement>(root.Elements(BookmarkElement));
        if (bookmarks.Count <= MaxBookmarks)
        {
            return;
        }

        bookmarks.Sort(static (a, b) => ParseDate((string?)a.Attribute(ModifiedAttribute)).CompareTo(ParseDate((string?)b.Attribute(ModifiedAttribute))));
        for (var i = 0; i < bookmarks.Count - MaxBookmarks; i++)
        {
            bookmarks[i].Remove();
        }
    }

    /// <summary>Creates an empty XBEL document.</summary>
    /// <returns>The document.</returns>
    internal static XDocument CreateDocument() => new(
        new XDeclaration("1.0", "UTF-8", null),
        new XElement(
            "xbel",
            new XAttribute("version", "1.0"),
            new XAttribute(XNamespace.Xmlns + "bookmark", BookmarkNs.NamespaceName),
            new XAttribute(XNamespace.Xmlns + "mime", MimeNs.NamespaceName)));

    /// <summary>Finds this application's entry.</summary>
    /// <param name="applications">The applications element.</param>
    /// <returns>The entry, if present.</returns>
    private static XElement? FindApplication(XElement applications)
    {
        foreach (var candidate in applications.Elements(ApplicationElement))
        {
            if (string.Equals((string?)candidate.Attribute(NameAttribute), ApplicationName, StringComparison.Ordinal))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>Gets the local path of a <c>file://</c> bookmark.</summary>
    /// <param name="bookmark">The bookmark.</param>
    /// <param name="path">The path.</param>
    /// <returns><see langword="true"/> for local files.</returns>
    private static bool TryGetLocalPath(XElement bookmark, out string path)
    {
        path = string.Empty;
        var uriText = (string?)bookmark.Attribute(HrefAttribute);
        if (uriText is null || !Uri.TryCreate(uriText, UriKind.Absolute, out var uri) || !uri.IsFile)
        {
            return false;
        }

        path = uri.LocalPath;
        return true;
    }

    /// <summary>Parses an XBEL timestamp.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The timestamp, or the minimum value.</returns>
    private static DateTimeOffset ParseDate(string? value) =>
        DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date) ? date : DateTimeOffset.MinValue;
}
