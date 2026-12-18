// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Writes the line a comparison shows for a document property that differs.</summary>
public static class MetadataDifferenceText
{
    /// <summary>Makes the words of the line of a differing property, naming both values, or saying one document has none.</summary>
    /// <param name="difference">The property that differs.</param>
    /// <returns>The words.</returns>
    public static string Describe(DocumentMetadataDifference difference)
    {
        ArgumentNullException.ThrowIfNull(difference);
        var before = string.IsNullOrEmpty(difference.Before) ? UiText.Get("(none)") : difference.Before;
        var after = string.IsNullOrEmpty(difference.After) ? UiText.Get("(none)") : difference.After;
        return UiText.Format("{0}: \"{1}\" in this document, \"{2}\" in the other", difference.Field, before, after);
    }
}
