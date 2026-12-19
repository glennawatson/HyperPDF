// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.Objects;

namespace HyperPdf.Engine;

/// <summary>Orders, inserts and imports pages.</summary>
internal static class PageOperations
{
    /// <summary>The degrees of a half turn. A page turned by anything else than a multiple of it lies on its side.</summary>
    private const int HalfTurn = 180;

    /// <summary>The pages of a pair when pages are shuffled in: one of the document's and one of the file's.</summary>
    private const int PairSize = 2;

    /// <summary>Gets the history label of a supported edit.</summary>
    /// <param name="kind">The requested operation.</param>
    /// <returns>The undo description.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The operation is unsupported.</exception>
    internal static string LabelFor(PageEditKind kind) => kind switch
    {
        PageEditKind.Delete => "Delete pages",
        PageEditKind.Rotate => "Rotate pages",
        PageEditKind.Move => "Move pages",
        PageEditKind.Duplicate => "Duplicate pages",
        PageEditKind.InsertBlank => "Insert blank page",
        PageEditKind.Reverse => "Reverse pages",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    /// <summary>Makes the order that puts each added page after the document's page with the same number.</summary>
    /// <param name="own">The document's pages, which come first in the old order.</param>
    /// <param name="added">The added pages, which follow them in the old order.</param>
    /// <returns>For each new place, the old index of the page that goes there.</returns>
    internal static int[] InterleavedOrder(int own, int added)
    {
        var order = new int[own + added];
        var pairs = Math.Min(own, added);
        for (var index = 0; index < pairs; index++)
        {
            order[index * PairSize] = index;
            order[(index * PairSize) + 1] = own + index;
        }

        // The pages of the longer one that have no partner keep their order at the end.
        var place = pairs * PairSize;
        for (var index = pairs; index < own; index++)
        {
            order[place] = index;
            place++;
        }

        for (var index = pairs; index < added; index++)
        {
            order[place] = own + index;
            place++;
        }

        return order;
    }

    /// <summary>Adds a page with nothing on it, as big as another page looks: its visible box, turned as the page is turned.</summary>
    /// <param name="document">The document being edited.</param>
    /// <param name="like">The page that gives the new page its size.</param>
    /// <param name="index">The index the new page takes.</param>
    internal static void InsertBlank(PdfDocument document, int like, int index)
    {
        var page = PdfDocumentPages.GetPage(document, like);
        var box = page.CropBox;
        var sideways = page.Rotation % HalfTurn != 0;
        PdfBlankPages.InsertPage(document, index, sideways ? box.Height : box.Width, sideways ? box.Width : box.Height);
    }

    /// <summary>Puts the selected pages in the opposite order. Every other page stays where it is.</summary>
    /// <param name="document">The document being edited.</param>
    /// <param name="pages">The selected page indexes, lowest first.</param>
    internal static void Reverse(PdfDocument document, ReadOnlySpan<int> pages)
    {
        var order = new int[document.PageCount];
        for (var index = 0; index < order.Length; index++)
        {
            order[index] = index;
        }

        for (var index = 0; index < pages.Length; index++)
        {
            order[pages[index]] = pages[pages.Length - 1 - index];
        }

        PdfDocumentPageOperations.ReorderPages(document, order);
    }

    /// <summary>Loads selected pages and the catalog structures that page operations carry or prune.</summary>
    /// <param name="document">The source document.</param>
    /// <param name="pages">The selected page indexes.</param>
    /// <param name="cancellationToken">Cancels loading.</param>
    /// <returns>A task completing when resources are ready.</returns>
    internal static async ValueTask PrefetchAsync(PdfDocument document, ReadOnlyMemory<int> pages, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await PdfPrefetcher.PrefetchAsync(document.Objects, document.Catalog, PdfPrefetchKind.Page, cancellationToken).ConfigureAwait(false);
        await HyperPdfEditPrefetch.OutlineAsync(document, cancellationToken).ConfigureAwait(false);
        await PrefetchFormsAsync(document, cancellationToken).ConfigureAwait(false);
        _ = await PdfDocumentSeparations.GetSeparationsAsync(document, cancellationToken).ConfigureAwait(false);
        for (var index = 0; index < pages.Length; index++)
        {
            _ = await PdfDocumentPages.GetPageAsync(document, pages.Span[index], cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Opens and preloads one file, transferring ownership to the pending import list.</summary>
    /// <param name="path">The PDF path.</param>
    /// <param name="pending">The owned sources prepared so far.</param>
    /// <param name="cancellationToken">Cancels opening and resource loading.</param>
    /// <returns>A task completing after the source is ready.</returns>
    internal static async ValueTask PrepareImportAsync(string path, List<ImportDocument> pending, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var source = await PdfDocumentReader.OpenAsync(path, null, cancellationToken).ConfigureAwait(false);
        try
        {
            ArgumentOutOfRangeException.ThrowIfZero(source.PageCount, nameof(path));
            var pages = new int[source.PageCount];
            for (var index = 0; index < pages.Length; index++)
            {
                pages[index] = index;
            }

            await PrefetchAsync(source, pages, cancellationToken).ConfigureAwait(false);
            pending.Add(new(source, pages));
        }
        catch
        {
            source.Dispose();
            throw;
        }
    }

    /// <summary>Makes a PDF with a page for each picture and opens it as an import covering every page.</summary>
    /// <param name="images">The pictures.</param>
    /// <param name="cancellationToken">Cancels building the pages.</param>
    /// <returns>The import, owned by the caller.</returns>
    internal static ImportDocument BuildImageImport(PageImageSource[] images, CancellationToken cancellationToken)
    {
        var source = PdfDocumentReader.Open(HyperPdfPictureDocuments.Create(images, cancellationToken), null);
        var pages = new int[source.PageCount];
        for (var index = 0; index < pages.Length; index++)
        {
            pages[index] = index;
        }

        return new(source, pages);
    }

    /// <summary>Loads every form-field subtree, including trees deeper than the page prefetch limit.</summary>
    /// <param name="document">The source document.</param>
    /// <param name="cancellationToken">Cancels loading.</param>
    /// <returns>A task completing when the field tree has been visited.</returns>
    private static async ValueTask PrefetchFormsAsync(PdfDocument document, CancellationToken cancellationToken)
    {
        var fields = document.Catalog.GetDictionary(KnownName.AcroForm)?.GetArray(KnownName.Fields);
        if (fields is null)
        {
            return;
        }

        var pending = new List<PdfArray> { fields };
        var visited = new HashSet<PdfDictionary>(ReferenceEqualityComparer.Instance);
        for (var index = 0; index < pending.Count; index++)
        {
            var children = pending[index];
            for (var child = 0; child < children.Count; child++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (children.GetDictionary(child) is not { } field || !visited.Add(field))
                {
                    continue;
                }

                await PdfPrefetcher.PrefetchAsync(document.Objects, field, PdfPrefetchKind.Page, cancellationToken).ConfigureAwait(false);
                if (field.GetArray(KnownName.Kids) is { } kids)
                {
                    pending.Add(kids);
                }
            }
        }
    }
}
