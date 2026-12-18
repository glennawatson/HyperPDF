// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdfLibrary.Document;

namespace HyperPdf.ViewModels.Services;

/// <summary>Runs an edit straight through the library and says whether the library made it or refused it.</summary>
internal static class LibraryEdit
{
    /// <summary>Makes one edit, which the library prepares for and serialises with other edits itself.</summary>
    /// <param name="library">The library document.</param>
    /// <param name="edit">The edit.</param>
    /// <param name="cancellationToken">Cancels the edit.</param>
    /// <returns>Whether the library made the edit, or why it refused.</returns>
    internal static async ValueTask<DocumentEditResult> RunAsync(PdfDocument library, Func<PdfDocument, CancellationToken, ValueTask> edit, CancellationToken cancellationToken)
    {
        try
        {
            await edit(library, cancellationToken).ConfigureAwait(false);
            return DocumentEditResult.Done;
        }
        catch (Exception exception) when (IsRefusal(exception))
        {
            return DocumentEditResult.Refused(exception.Message);
        }
    }

    /// <summary>Makes one edit that needs nothing loaded first.</summary>
    /// <param name="library">The library document.</param>
    /// <param name="edit">The edit.</param>
    /// <returns>Whether the library made the edit, or why it refused.</returns>
    internal static DocumentEditResult Run(PdfDocument library, Action<PdfDocument> edit)
    {
        try
        {
            edit(library);
            return DocumentEditResult.Done;
        }
        catch (Exception exception) when (IsRefusal(exception))
        {
            return DocumentEditResult.Refused(exception.Message);
        }
    }

    /// <summary>Determines whether a failure is the library refusing an edit, as when a document is certified or names something that is gone.</summary>
    /// <param name="exception">The failure.</param>
    /// <returns><see langword="true"/> when the library refused.</returns>
    internal static bool IsRefusal(Exception exception) => exception is (InvalidOperationException and not ObjectDisposedException) or ArgumentException;
}
