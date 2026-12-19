// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using HyperPdf.Core.Documents;
using HyperPdfLibrary;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.Metadata;

namespace HyperPdf.ViewModels.Preferences;

/// <summary>Lists the facts of a document for its properties.</summary>
internal static class DocumentFacts
{
    /// <summary>Bytes in a kibibyte.</summary>
    private const double Kibibyte = 1024;

    /// <summary>Lists the properties of the document's XMP packet.</summary>
    /// <param name="library">The document, or <see langword="null"/> when the tab has none open.</param>
    /// <returns>The properties, or none when there is no packet or it is too damaged to read.</returns>
    internal static XmpListedProperty[] ListXmp(PdfDocument? library)
    {
        if (library is null)
        {
            return [];
        }

        try
        {
            return PdfDocumentMetadata.GetXmp(library) is { } xmp ? XmpPropertyListing.List(xmp) : [];
        }
        catch (PdfException)
        {
            // A damaged packet only means the properties cannot be listed.
            return [];
        }
    }

    /// <summary>Adds the rows the document's information gives.</summary>
    /// <param name="entries">The list.</param>
    /// <param name="metadata">The document's metadata.</param>
    internal static void AddMetadata(List<PropertyEntry> entries, DocumentMetadata metadata)
    {
        Add(entries, nameof(DocumentMetadata.Title), metadata.Title);
        Add(entries, "Author", metadata.Author);
        Add(entries, "Subject", metadata.Subject);
        Add(entries, "Keywords", metadata.Keywords);
        Add(entries, "Creator", metadata.Creator);
        Add(entries, "Producer", metadata.Producer);
        Add(entries, "Created", metadata.Created?.ToLocalTime().ToString("g", CultureInfo.CurrentCulture));
        Add(entries, "Modified", metadata.Modified?.ToLocalTime().ToString("g", CultureInfo.CurrentCulture));
        Add(entries, "PDF version", metadata.FormatVersion);
        entries.Add(
            new(
                LocalizedMessage.Get(UiText, metadata.WrappedFileName is null ? "Encrypted" : "Wrapper encrypted"),
                LocalizedMessage.Get(UiText, metadata.IsEncrypted ? "Yes" : "No")));
        Add(entries, "Integrity protection (PDF MAC)", metadata.Integrity?.Summary);
        AddFileFacts(entries, metadata);
        Add(entries, "Encrypted file inside", metadata.WrappedFileName);
        Add(entries, "Cryptographic filter", metadata.WrappedCryptographicFilter);
    }

    /// <summary>Adds a property when it has a value.</summary>
    /// <param name="entries">The list.</param>
    /// <param name="name">The name.</param>
    /// <param name="value">The value.</param>
    internal static void Add(List<PropertyEntry> entries, string name, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            entries.Add(new(LocalizedMessage.Get(UiText, name), LocalizedMessage.Literal(value)));
        }
    }

    /// <summary>Formats a byte count.</summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>The text.</returns>
    internal static LocalizedMessage FormatSize(long bytes)
    {
        var size = (double)bytes;
        string[] units = ["bytes", "KiB", "MiB", "GiB"];
        var unit = 0;
        while (size >= Kibibyte && unit < units.Length - 1)
        {
            size /= Kibibyte;
            unit++;
        }

        var number = LocalizedMessage.Literal(string.Create(CultureInfo.CurrentCulture, $"{size:0.#} "));
        var label = unit == 0 ? LocalizedMessage.Get(UiText, units[unit]) : LocalizedMessage.Literal(units[unit]);
        return LocalizedMessage.Concat(number, label);
    }

    /// <summary>Adds the rows that say how the file is built: whether it is linearized and whether it is a tagged PDF.</summary>
    /// <param name="entries">The list.</param>
    /// <param name="metadata">The document's metadata.</param>
    private static void AddFileFacts(List<PropertyEntry> entries, DocumentMetadata metadata)
    {
        entries.Add(new(LocalizedMessage.Get(UiText, "Linearized"), LocalizedMessage.Get(UiText, metadata.IsLinearized ? "Yes" : "No")));
        entries.Add(new(LocalizedMessage.Get(UiText, "Tagged PDF"), LocalizedMessage.Get(UiText, metadata.OpenHints.IsTagged ? "Yes" : "No")));
    }
}
