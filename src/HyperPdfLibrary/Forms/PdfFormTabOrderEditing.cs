// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdfLibrary.Document;
using HyperPdfLibrary.Editing;
using HyperPdfLibrary.Objects;
using HyperPdfLibrary.Writing;

namespace HyperPdfLibrary.Forms;

/// <summary>Writes the order of form widgets in a page's annotation array.</summary>
internal static class PdfFormTabOrderEditing
{
    /// <summary>Reorders the widgets without moving the other annotations.</summary>
    /// <param name="document">The document.</param>
    /// <param name="pageIndex">The zero-based page.</param>
    /// <param name="widgets">The previous annotation indexes of all widgets in the new order.</param>
    /// <param name="cancellationToken">Cancels the edit.</param>
    /// <returns>A reason the edit was declined, or null.</returns>
    internal static string? Set(PdfDocument document, int pageIndex, int[] widgets, CancellationToken cancellationToken)
    {
        if ((uint)pageIndex >= (uint)document.PageCount)
        {
            return "That page is no longer in the document.";
        }

        var page = PdfDocumentPages.GetPage(document, pageIndex);
        if (!page.Id.IsValid || page.Dictionary.GetArray(KnownName.Annots) is not { } annotations)
        {
            return "This page has no editable form fields.";
        }

        if (page.Dictionary.IsName(KnownName.Tabs, KnownName.S) || PdfUaClaimGuard.ClaimedPart(document.Objects) is not null)
        {
            return "This page follows the document's tags. Change the form's order in the Tags panel.";
        }

        var existing = new List<int>();
        PdfFormOrder.GetTabSequence(PdfDocumentForms.GetForm(document), pageIndex, existing, cancellationToken);
        if (widgets.Length != existing.Count || !new HashSet<int>(existing).SetEquals(widgets))
        {
            return "The fields changed. Reopen the tab order editor.";
        }

        var copy = Reorder(document, annotations, existing, widgets, cancellationToken);
        Publish(document, page, copy, cancellationToken);
        return null;
    }

    /// <summary>Replaces the widget slots in the page's annotation array.</summary>
    /// <param name="document">Owns the new array.</param>
    /// <param name="annotations">The original annotations.</param>
    /// <param name="existing">The slots occupied by form widgets.</param>
    /// <param name="widgets">The widgets in the requested order.</param>
    /// <param name="cancellationToken">Cancels the copy.</param>
    /// <returns>The new annotation array.</returns>
    private static PdfArray Reorder(PdfDocument document, PdfArray annotations, List<int> existing, int[] widgets, CancellationToken cancellationToken)
    {
        existing.Sort();
        var copy = new PdfArray(document.Objects, annotations.Count);
        var widget = 0;
        for (var i = 0; i < annotations.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var take = i;
            if (widget < existing.Count && existing[widget] == i)
            {
                take = widgets[widget];
                widget++;
            }

            copy.Add(annotations.GetRaw(take));
        }

        return copy;
    }

    /// <summary>Saves the widget order in one undoable page edit.</summary>
    /// <param name="document">Owns the page.</param>
    /// <param name="page">The page to edit.</param>
    /// <param name="annotations">The proposed annotation array.</param>
    /// <param name="cancellationToken">Cancels before publication.</param>
    private static void Publish(PdfDocument document, PdfPage page, PdfArray annotations, CancellationToken cancellationToken)
    {
        var dictionary = page.Dictionary.Clone();
        dictionary.Set(KnownName.Annots, PdfValue.FromArray(annotations));
        if (PdfDocumentVersioning.GetVersion(document) >= PdfVersion.Pdf20)
        {
            dictionary.Set(KnownName.Tabs, PdfValue.FromName(KnownName.A));
        }
        else
        {
            // Older PDF versions use annotation order when the page omits an explicit Tabs value.
            _ = dictionary.Remove(KnownName.Tabs);
        }

        cancellationToken.ThrowIfCancellationRequested();
        PdfDocumentEditing.RunEdit(
            document,
            "Change form tab order",
            PdfChangeKinds.Other,
            PdfCacheScopes.None,
            new TabOrderEdit(page.Id, dictionary),
            static (transaction, edit) => transaction.Replace(edit.Page, PdfValue.FromDictionary(edit.Dictionary)));
    }

    /// <summary>The new page dictionary.</summary>
    /// <param name="Page">Its object id.</param>
    /// <param name="Dictionary">The page dictionary to publish.</param>
    private readonly record struct TabOrderEdit(PdfObjectId Page, PdfDictionary Dictionary);
}
