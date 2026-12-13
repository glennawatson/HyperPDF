// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.ViewModels.Rendering;
using HyperPdf.ViewModels.Services;
using HyperPresentation.Rendering.Cpu;

namespace HyperPdf.Desktop.Tests;

/// <summary>A render head over the software backend, for drawing views without a window.</summary>
/// <param name="backend">The backend pages are rendered into.</param>
[DebuggerDisplay("CpuRenderHead")]
internal sealed class CpuRenderHead(CpuRenderBackend backend) : IRenderHead
{
    /// <inheritdoc/>
    public string NoticesFolder => AppContext.BaseDirectory;

    /// <inheritdoc/>
    public IOwnedSurfaceFactory CreateSurfaceFactory(Action recoverSoftware) => new WindowSurfaceFactory(backend.Surfaces);

    /// <inheritdoc/>
    public void InvalidateDisplay()
    {
        // Nothing shows the frames; the test draws when it chooses.
    }

    /// <inheritdoc/>
    public DecodedImage? LoadImage(string path) => null;
}
