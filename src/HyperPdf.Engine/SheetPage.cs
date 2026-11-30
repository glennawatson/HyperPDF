// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdfLibrary.Objects;

namespace HyperPdf.Engine;

/// <summary>A page form and its size on an output sheet.</summary>
/// <param name="Form">The page form object.</param>
/// <param name="Width">The page width in points of physical size (user space width times the user unit).</param>
/// <param name="Height">The page height in points of physical size.</param>
/// <param name="UserUnit">The size of a user space unit in points; the form is drawn in user space.</param>
internal readonly record struct SheetPage(PdfObjectId Form, float Width, float Height, float UserUnit);
