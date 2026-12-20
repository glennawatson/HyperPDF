// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.Editing;

namespace HyperPdf.Engine;

/// <summary>Applies page changes to a document.</summary>
internal static class PageChanges
{
    /// <summary>Applies a page edit inside the caller's transaction.</summary>
    /// <param name="document">The document being edited.</param>
    /// <param name="request">The operation, its frozen page selection and its turn or destination index.</param>
    /// <param name="report">Receives what a deletion or copy could not keep, or <see langword="null"/>.</param>
    /// <param name="cancellationToken">Cancels page copying.</param>
    internal static void ApplyCore(PdfDocument document, in PageEditRequest request, PdfPageEditReport? report, CancellationToken cancellationToken)
    {
        var pages = request.Pages.Span;
        var value = request.Value;
        switch (request.Kind)
        {
            case PageEditKind.Delete:
                {
                    PdfDocumentPageOperations.DeletePages(document, pages, report);
                    break;
                }

            case PageEditKind.Rotate:
                {
                    PdfDocumentPageOperations.RotatePages(document, pages, value);
                    break;
                }

            case PageEditKind.Move:
                {
                    PdfDocumentPageOperations.MovePages(document, pages, value);
                    break;
                }

            case PageEditKind.Duplicate:
                {
                    PdfDocumentPageOperations.InsertPages(document, value, document, pages, report, cancellationToken);
                    break;
                }

            case PageEditKind.InsertBlank:
                {
                    PageOperations.InsertBlank(document, pages[0], value);
                    break;
                }

            case PageEditKind.Reverse:
                {
                    PageOperations.Reverse(document, pages);
                    break;
                }
        }
    }
}
