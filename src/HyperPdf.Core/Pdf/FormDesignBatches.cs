// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdfLibrary.Document;
using HyperPdfLibrary.Forms;

namespace HyperPdf.Engine;

/// <summary>Applies a batch of form changes to a document.</summary>
internal static class FormDesignBatches
{
    /// <summary>Writes all approved fields in one edit.</summary>
    /// <param name="document">The library document.</param>
    /// <param name="batch">The field designs and token.</param>
    /// <returns>The reason for declining an empty batch, or null.</returns>
    internal static string? ApplyBatch(PdfDocument document, DesignBatch batch)
    {
        ArgumentNullException.ThrowIfNull(batch.Fields);
        var definitions = new PdfFieldDefinition[batch.Fields.Length];
        for (var i = 0; i < definitions.Length; i++)
        {
            batch.Token.ThrowIfCancellationRequested();
            definitions[i] = HyperPdfFormDesignMapping.ToDefinition(document, batch.Fields[i]);
        }

        return PdfFormFieldCreation.CreateFields(document, definitions, batch.Token).Length > 0 ? null : "Choose fields to add first.";
    }

    /// <summary>Finds a field by its fully qualified name.</summary>
    /// <param name="document">The library document.</param>
    /// <param name="name">The name.</param>
    /// <param name="cancellationToken">Cancels the walk.</param>
    /// <returns>The field, or <see langword="null"/>.</returns>
    internal static PdfFieldDetails? FindField(PdfDocument document, string name, CancellationToken cancellationToken)
    {
        var fields = PdfFormFieldEditing.GetFields(document, cancellationToken);
        foreach (var field in fields)
        {
            if (string.Equals(field.Name, name, StringComparison.Ordinal))
            {
                return field;
            }
        }

        return null;
    }
}
