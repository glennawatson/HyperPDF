// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdfLibrary.Document;
using HyperPdfLibrary.Forms.Scripting;
namespace HyperPdf.Engine;

/// <summary>Implements ContentInspection over the document's owned state.</summary>
internal static class HyperPdfContentInspection
{
    /// <summary>Determines whether a page has a field script that is not one of the formats and sums that are run.</summary>
    /// <param name="self">The owning document.</param>
    /// <param name="pageIndex">The page.</param>
    /// <returns><see langword="true"/> when a script would be needed that is not run.</returns>
    internal static bool HasUnknownScripts(HyperPdfDocument self, int pageIndex)
    {
        var visitor = default(UnrecognisedScriptVisitor);
        return PdfDocumentContent.VisitWidgetScripts(self.Document, pageIndex, ref visitor, CancellationToken.None);
    }

    /// <summary>Stops at the first script that is not one of the formats and sums that are run.</summary>
    private readonly struct UnrecognisedScriptVisitor : IWidgetScriptVisitor
    {
        /// <inheritdoc/>
        public bool Visit(ReadOnlySpan<char> script) => !FormScript.IsRecognised(script);
    }
}
