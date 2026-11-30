// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdfLibrary.Document;
using HyperPdfLibrary.Metadata;
using HyperPdfLibrary.Objects;

namespace HyperPdfLibrary.Conformance;

/// <summary>Reads the PDF/A part a document claims, for writers that must keep the claim valid.</summary>
internal static class PdfAClaimReading
{
    /// <summary>Reads <c>pdfaid:part</c> from the catalog's XMP.</summary>
    /// <param name="store">The document's objects.</param>
    /// <returns>The part, or 0 when the document makes no PDF/A claim.</returns>
    internal static int ReadPart(PdfObjectStore store)
    {
        var packet = store.Catalog.GetStream(KnownName.Metadata).DecodeOrEmpty();
        return packet.Length == 0 ? 0 : XmpParser.Parse(packet, CancellationToken.None).PdfAPart ?? 0;
    }

    /// <summary>Determines whether the catalog's XMP claims PDF/A (<c>pdfaid:part</c>) or PDF/UA (<c>pdfuaid:part</c>).</summary>
    /// <param name="store">The document's objects.</param>
    /// <returns><see langword="true"/> when either claim is present.</returns>
    internal static bool ClaimsPdfAOrPdfUa(PdfObjectStore store)
    {
        var packet = store.Catalog.GetStream(KnownName.Metadata).DecodeOrEmpty();
        if (packet.Length == 0)
        {
            return false;
        }

        var xmp = XmpParser.Parse(packet, CancellationToken.None);
        return xmp.PdfAPart is not null || xmp.PdfUaPart is not null;
    }

    /// <summary>Reads the whole claim, part and conformance letter, from the catalog's XMP.</summary>
    /// <param name="store">The document's objects.</param>
    /// <returns>The claim, or <see langword="null"/> when the document makes none.</returns>
    internal static PdfAClaim? ReadClaim(PdfObjectStore store)
    {
        var packet = store.Catalog.GetStream(KnownName.Metadata).DecodeOrEmpty();
        return packet.Length == 0 ? null : PdfDocumentConformance.ReadPdfAClaim(XmpParser.Parse(packet, CancellationToken.None));
    }
}
