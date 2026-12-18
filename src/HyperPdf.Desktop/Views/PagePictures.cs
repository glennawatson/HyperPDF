// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPresentation.Controls.Elements;

namespace HyperPdf.Desktop.Views;

/// <summary>Converts the page pictures view models give into the pictures layouts show.</summary>
public static class PagePictures
{
    /// <summary>Wraps a page picture's pixels for an image view, without copying them; both hold tightly packed BGRA rows.</summary>
    /// <param name="picture">The page picture.</param>
    /// <returns>The picture an image view shows.</returns>
    public static ImagePixels ToImage(PageImageSource picture) => new(picture.Width, picture.Height, picture.Pixels);
}
