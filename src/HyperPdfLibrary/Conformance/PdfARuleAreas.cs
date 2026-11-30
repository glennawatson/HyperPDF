// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdfLibrary.Conformance;

/// <summary>Lists the PDF/A rule areas the validator runs, in order.</summary>
internal static class PdfARuleAreas
{
    /// <summary>Gets every rule area.</summary>
    /// <returns>The areas.</returns>
    internal static PdfARuleArea[] All() =>
    [
        new("document", PdfADocumentRules.Rules, PdfADocumentRules.Check),
        new("graphics", PdfAGraphicsRules.Rules, PdfAGraphicsRules.Check),
        new("structure types", PdfAStructureElementRules.Rules, PdfAStructureElementRules.Check),
        new("annotations", PdfAAnnotationRules.Rules, PdfAAnnotationRules.Check),
        new("appearances", PdfAAppearanceRules.Rules, PdfAAppearanceRules.Check),
        new("actions", PdfAActionRules.Rules, PdfAActionRules.Check),
        new("form fields", PdfAFormRules.Rules, PdfAFormRules.Check),
        new("optional content", PdfAOptionalContentRules.Rules, PdfAOptionalContentRules.Check),
        new("page transparency", PdfAPageRules.Rules, PdfAPageRules.Check),
        new("colour", PdfAColourRules.Rules, PdfAColourRules.Check),
        new("metadata", PdfAMetadataRules.Rules, PdfAMetadataRules.Check),
        new("file structure", PdfAFileStructureRules.Rules, PdfAFileStructureRules.Check),
        new("fonts", PdfAFontRules.Rules, PdfAFontRules.Check),
    ];
}
