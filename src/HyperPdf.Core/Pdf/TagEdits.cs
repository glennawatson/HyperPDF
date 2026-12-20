// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.Structure.Tagged;

namespace HyperPdf.Engine;

/// <summary>Finds and converts the tags of a document.</summary>
internal static class TagEdits
{
    /// <summary>Describes an element for the app.</summary>
    /// <param name="element">The element.</param>
    /// <returns>The tag.</returns>
    internal static DocumentTag ToTag(PdfStructureElement element)
    {
        var children = 0;
        foreach (var kid in element.Kids)
        {
            if (kid.Element is not null)
            {
                children++;
            }
        }

        return new(
            element.Id.Number,
            element.RawType,
            element.Depth,
            element.PageIndex,
            element.AlternateText,
            element.ActualText,
            element.Expansion,
            element.Title,
            element.Dictionary.GetText(HyperPdfLibrary.Objects.KnownName.Lang),
            element.Kids.Count - children,
            children,
            string.Equals(element.MappedType, "TH", StringComparison.Ordinal),
            (DocumentTableScope)element.Attributes.Scope,
            element.MappedType is "TH" or "TD",
            element.Attributes.RowSpan,
            element.Attributes.ColumnSpan,
            string.Equals(element.MappedType, "L", StringComparison.Ordinal),
            element.Attributes.ListNumbering,
            element.Attributes.Placement);
    }

    /// <summary>Maps the app's text field to the library's.</summary>
    /// <param name="field">The app's field.</param>
    /// <returns>The library's field.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The field is not a known text.</exception>
    internal static PdfStructureTextField Map(DocumentTagField field) => field switch
    {
        DocumentTagField.AlternateText => PdfStructureTextField.AlternateText,
        DocumentTagField.ActualText => PdfStructureTextField.ActualText,
        DocumentTagField.Expansion => PdfStructureTextField.Expansion,
        DocumentTagField.Title => PdfStructureTextField.Title,
        DocumentTagField.Language => PdfStructureTextField.Language,
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, "Not a known text."),
    };

    /// <summary>Finds the element with an object number, which a refusal reports when it is gone.</summary>
    /// <param name="document">The library document.</param>
    /// <param name="number">The object number.</param>
    /// <returns>The element.</returns>
    /// <exception cref="ArgumentException">The document has no such tag.</exception>
    internal static PdfStructureElement Require(PdfDocument document, int number) =>
        Find(document, number) ?? throw new ArgumentException("That tag is no longer in the document.", nameof(number));

    /// <summary>Finds the element with an object number.</summary>
    /// <param name="document">The library document.</param>
    /// <param name="number">The object number.</param>
    /// <returns>The element, or <see langword="null"/>.</returns>
    internal static PdfStructureElement? Find(PdfDocument document, int number)
    {
        if (number <= 0 || PdfDocumentTagged.GetStructureTree(document) is not { } tree)
        {
            return null;
        }

        var pending = new Stack<PdfStructureElement>(tree.Roots);
        while (pending.TryPop(out var element))
        {
            if (element.Id.Number == number)
            {
                return element;
            }

            foreach (var kid in element.Kids)
            {
                if (kid.Element is { } child)
                {
                    pending.Push(child);
                }
            }
        }

        return null;
    }
}
