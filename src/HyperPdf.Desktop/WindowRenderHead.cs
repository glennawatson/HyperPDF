// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperPdf.Engine;
using HyperPdf.ViewModels.Rendering;
using HyperPdf.ViewModels.Services;
using HyperPresentation.Windowing.Windows;

namespace HyperPdf.Desktop;

/// <summary>The render head of the native viewer: tiles come from the window's render backend and a display refresh is a frame request.</summary>
/// <param name="window">The window the viewer draws into.</param>
[DebuggerDisplay("WindowRenderHead: {window.Backend.Kind}")]
public sealed class WindowRenderHead(IPlatformWindow window) : IRenderHead
{
    /// <inheritdoc/>
    public string NoticesFolder => AppContext.BaseDirectory;

    /// <inheritdoc/>
    public IOwnedSurfaceFactory CreateSurfaceFactory(Action recoverSoftware)
    {
        // The backend was chosen when the window opened, and a GPU backend that fails falls back there, so there is no later recovery to ask for.
        _ = recoverSoftware;
        return new WindowSurfaceFactory(window.Backend.Surfaces);
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void InvalidateDisplay() => window.RequestFrame();

    /// <inheritdoc/>
    public DecodedImage? LoadImage(string path) =>
        string.IsNullOrEmpty(path) || HyperPdfPictureFiles.Read(path, CancellationToken.None) is not { } picture
            ? null
            : new(Path.GetFileName(path), picture.Pixels, picture.Width, picture.Height);
}
