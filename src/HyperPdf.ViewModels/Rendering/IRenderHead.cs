// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPresentation.Core.Rendering;

namespace HyperPdf.ViewModels.Rendering;

/// <summary>What the UI toolkit supplies to the viewer: where tiles are drawn, how a frame is requested and how pictures are read.</summary>
public interface IRenderHead
{
    /// <summary>Gets the folder that holds the third-party notices file the Licences window shows.</summary>
    string NoticesFolder { get; }

    /// <summary>Gets the factory for the tiles the render workers fill; the window's render backend owns it.</summary>
    IRenderSurfaceFactory Surfaces { get; }

    /// <summary>Starts a frame for every open window, even when no page canvas is attached.</summary>
    void InvalidateDisplay();

    /// <summary>Reads a picture of a signature (PNG, JPEG, BMP or WebP) into straight-alpha BGRA pixels.</summary>
    /// <param name="path">The file.</param>
    /// <returns>The image, or <see langword="null"/> when the file cannot be read as a picture.</returns>
    DecodedImage? LoadImage(string path);
}
