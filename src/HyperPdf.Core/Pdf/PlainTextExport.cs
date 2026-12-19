// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdfLibrary.Document;

namespace HyperPdf.Engine;

/// <summary>Writes a document's pages as plain text.</summary>
internal static class PlainTextExport
{
    /// <summary>Writes each page's text with a blank line between pages.</summary>
    /// <param name="document">The library document.</param>
    /// <param name="output">Receives the text.</param>
    /// <param name="cancellationToken">Stops the work between pages.</param>
    /// <returns>A task that completes once every page is written.</returns>
    internal static async Task WritePlainAsync(PdfDocument document, TextWriter output, CancellationToken cancellationToken)
    {
        for (var index = 0; index < document.PageCount; index++)
        {
            var page = await PdfDocumentText.GetTextPageAsync(document, index, cancellationToken).ConfigureAwait(false);
            await output.WriteLineAsync(page.Text.AsMemory(), cancellationToken).ConfigureAwait(false);
            await output.WriteLineAsync(ReadOnlyMemory<char>.Empty, cancellationToken).ConfigureAwait(false);
        }
    }
}
