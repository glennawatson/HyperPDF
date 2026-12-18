// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdfLibrary.Document;
using HyperPdfLibrary.Navigation;
using HyperPdfLibrary.Objects;

namespace HyperPdf.ViewModels.Sidebar;

/// <summary>Edits an open document's bookmarks straight through the library, naming each by the object number the view lists.</summary>
internal static class OutlineBookmarkEdits
{
    /// <summary>The index that appends.</summary>
    internal const int Append = -1;

    /// <summary>Adds a bookmark that goes to the top of a page.</summary>
    /// <param name="library">The library document.</param>
    /// <param name="parentNumber">The parent's object number; 0 for the top level.</param>
    /// <param name="title">The title.</param>
    /// <param name="pageIndex">The page.</param>
    /// <param name="cancellationToken">Cancels the edit.</param>
    /// <returns>A task that ends once the bookmark is added.</returns>
    internal static async ValueTask AddAsync(PdfDocument library, int parentNumber, string title, int pageIndex, CancellationToken cancellationToken)
    {
        var parent = await FindAsync(library, parentNumber, cancellationToken).ConfigureAwait(false);
        var target = PdfBookmarkTarget.ToPage(PdfExplicitDestination.TopOfPage(pageIndex));
        _ = await PdfDocumentOutlineEditing.AddBookmarkAsync(library, parent, Append, new(title, target), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Gives a bookmark a new title.</summary>
    /// <param name="library">The library document.</param>
    /// <param name="number">The bookmark's object number.</param>
    /// <param name="title">The new title.</param>
    /// <param name="cancellationToken">Cancels the edit.</param>
    /// <returns>A task that ends once the bookmark is renamed.</returns>
    internal static async ValueTask RenameAsync(PdfDocument library, int number, string title, CancellationToken cancellationToken)
    {
        var id = await FindAsync(library, number, cancellationToken).ConfigureAwait(false);
        await PdfDocumentOutlineEditing.RenameBookmarkAsync(library, id, title, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Removes a bookmark and the bookmarks below it.</summary>
    /// <param name="library">The library document.</param>
    /// <param name="number">The bookmark's object number.</param>
    /// <param name="cancellationToken">Cancels the edit.</param>
    /// <returns>A task that ends once the bookmark is removed.</returns>
    internal static async ValueTask RemoveAsync(PdfDocument library, int number, CancellationToken cancellationToken)
    {
        var id = await FindAsync(library, number, cancellationToken).ConfigureAwait(false);
        await PdfDocumentOutlineEditing.RemoveBookmarkAsync(library, id, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Moves a bookmark under a parent.</summary>
    /// <param name="library">The library document.</param>
    /// <param name="number">The bookmark's object number.</param>
    /// <param name="parentNumber">The new parent's object number; 0 for the top level.</param>
    /// <param name="index">The position, or <see cref="Append"/> for the end.</param>
    /// <param name="cancellationToken">Cancels the edit.</param>
    /// <returns>A task that ends once the bookmark is moved.</returns>
    internal static async ValueTask MoveAsync(PdfDocument library, int number, int parentNumber, int index, CancellationToken cancellationToken)
    {
        var id = await FindAsync(library, number, cancellationToken).ConfigureAwait(false);
        var parent = await FindAsync(library, parentNumber, cancellationToken).ConfigureAwait(false);
        await PdfDocumentOutlineEditing.MoveBookmarkAsync(library, id, parent, index, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Finds the entry with an object number.</summary>
    /// <param name="library">The library document.</param>
    /// <param name="number">The object number; 0 stands for the top level.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The entry's object, or an invalid id for the top level.</returns>
    /// <exception cref="ArgumentException">The document has no such entry.</exception>
    private static async ValueTask<PdfObjectId> FindAsync(PdfDocument library, int number, CancellationToken cancellationToken)
    {
        if (number == 0)
        {
            return default;
        }

        var pending = new Stack<PdfOutlineItem>(await PdfDocumentNavigation.GetOutlineAsync(library, cancellationToken).ConfigureAwait(false));
        while (pending.TryPop(out var item))
        {
            if (item.Id.Number == number)
            {
                return item.Id;
            }

            foreach (var child in item.Children)
            {
                pending.Push(child);
            }
        }

        throw new ArgumentException("That bookmark is no longer in the document.", nameof(number));
    }
}
