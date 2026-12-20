// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Attachments;
using HyperPdf.Core.Documents;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Checks what a document requires of the app.</summary>
internal static class RequirementChecks
{
    /// <summary>Checks the document and each page.</summary>
    /// <param name="check">The content check.</param>
    /// <param name="document">The document.</param>
    /// <param name="attachments">The attached files.</param>
    /// <returns>What cannot be shown or run.</returns>
    internal static UnsupportedContent Check(IContentCheck check, IDocument document, int attachments)
    {
        var content = check.CheckDocument();
        var pages = document.GetPageSizes().Length;

        // A portfolio whose collection data HyperPDF reads is shown in the attachments panel, so it needs no warning.
        if (pages > 0 && attachments > 0 && DocumentFeature<IAttachmentSource>.Get(document)?.GetPortfolioSummary() is null
            && ContentWarnings.LooksLikePortfolio(attachments, document.GetText(0, 0, document.GetCharacterCount(0))))
        {
            content |= UnsupportedContent.Portfolio;
        }

        // Once a page has shown every kind a page can hold, the rest of the pages cannot add anything.
        const UnsupportedContent pageKinds = UnsupportedContent.Multimedia | UnsupportedContent.ThreeD | UnsupportedContent.JavaScript | UnsupportedContent.UnreadableImages
            | UnsupportedContent.UnreadableStreams;
        for (var page = 0; page < pages && !document.IsDisposed && (content & pageKinds) != pageKinds; page++)
        {
            content |= check.CheckPage(page);
        }

        return content;
    }
}
