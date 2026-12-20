// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Annotations;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Names the kind of mark each tool makes.</summary>
internal static class AnnotationToolKinds
{
    /// <summary>Gets the markup kind a tool creates, or <see langword="null"/> when it does not mark text.</summary>
    /// <param name="tool">The tool.</param>
    /// <returns>The kind.</returns>
    internal static AnnotationKind? GetMarkupKind(AnnotationTool tool) => tool switch
    {
        AnnotationTool.Highlight => AnnotationKind.Highlight,
        AnnotationTool.Underline => AnnotationKind.Underline,
        AnnotationTool.StrikeOut => AnnotationKind.StrikeOut,
        AnnotationTool.RedactText => AnnotationKind.Redaction,
        _ => null,
    };

    /// <summary>Gets what a drag draws with a tool, or <see langword="null"/> when the tool does not draw by dragging.</summary>
    /// <param name="tool">The tool.</param>
    /// <returns>The kind; a callout is dragged from what it points at to where its text goes.</returns>
    internal static AnnotationKind? GetShapeKind(AnnotationTool tool) => tool switch
    {
        AnnotationTool.Rectangle => AnnotationKind.Rectangle,
        AnnotationTool.Ellipse => AnnotationKind.Ellipse,
        AnnotationTool.Arrow => AnnotationKind.Arrow,
        AnnotationTool.Line => AnnotationKind.Line,
        AnnotationTool.Callout => AnnotationKind.Callout,
        AnnotationTool.Redact => AnnotationKind.Redaction,
        _ => null,
    };

    /// <summary>Gets the shape a tool draws point by point, or <see langword="null"/> when it does not.</summary>
    /// <param name="tool">The tool.</param>
    /// <returns>The kind.</returns>
    internal static AnnotationKind? GetPolygonKind(AnnotationTool tool) => tool switch
    {
        AnnotationTool.Polygon => AnnotationKind.Polygon,
        AnnotationTool.Cloud => AnnotationKind.Cloud,
        AnnotationTool.PolyLine => AnnotationKind.PolyLine,
        _ => null,
    };
}
