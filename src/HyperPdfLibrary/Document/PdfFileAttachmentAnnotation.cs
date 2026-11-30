// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdfLibrary.Objects;

namespace HyperPdfLibrary.Document;

/// <summary>A file attachment annotation: an icon on a page that holds an embedded file.</summary>
/// <param name="PageIndex">The zero based index of the page.</param>
/// <param name="Id">The annotation's object.</param>
/// <param name="FileName">The attached file's name, or <see langword="null"/> when the annotation has no usable file specification.</param>
/// <param name="Icon">The icon name the annotation sets, such as <c>PushPin</c>; the standard's default when it sets none.</param>
/// <param name="Contents">The annotation's text, or <see langword="null"/> for none.</param>
/// <param name="FileSpecification">The object of the file specification, or an invalid id when it is stored inside the annotation.</param>
[DebuggerDisplay("PdfFileAttachmentAnnotation: page {PageIndex} {FileName}")]
public sealed record PdfFileAttachmentAnnotation(int PageIndex, PdfObjectId Id, string? FileName, string Icon, string? Contents, PdfObjectId FileSpecification)
{
    /// <summary>Gets the annotation's rectangle (<c>/Rect</c>) in default user space, which is empty when it has none.</summary>
    public PdfRectangle Bounds { get; init; }

    /// <summary>Gets the stream holding the attached file, or <see langword="null"/> when the file specification embeds none.</summary>
    public PdfStream? Data { get; init; }
}
