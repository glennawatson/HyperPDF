// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Tests.Fakes;
using HyperPresentation.Core.Rendering;

namespace HyperPdf.ViewModels.Tests;

/// <summary>A render head with no toolkit: tiles are plain memory, and it records what the view models ask of it.</summary>
[DebuggerDisplay("FakeRenderHead: {InvalidateCount} frames")]
public sealed class FakeRenderHead : IRenderHead
{
    /// <summary>The number of frames requested.</summary>
    private int _invalidateCount;

    /// <summary>Gets the number of frames requested so far.</summary>
    public int InvalidateCount => Volatile.Read(ref _invalidateCount);

    /// <summary>Gets or sets the picture the head returns for any path.</summary>
    public DecodedImage? Image { get; set; }

    /// <summary>Gets the paths the head was asked to read.</summary>
    public List<string> ReadPaths { get; } = [];

    /// <inheritdoc/>
    public string NoticesFolder { get; set; } = Path.Combine(Path.GetTempPath(), "hyperpdf-no-notices");

    /// <inheritdoc/>
    public IRenderSurfaceFactory Surfaces { get; init; } = new Factory();

    /// <inheritdoc/>
    public void InvalidateDisplay() => Interlocked.Increment(ref _invalidateCount);

    /// <inheritdoc/>
    public DecodedImage? LoadImage(string path)
    {
        ReadPaths.Add(path);
        return Image;
    }

    /// <summary>A factory whose tiles are plain memory.</summary>
    [DebuggerDisplay("Factory")]
    private sealed class Factory : IRenderSurfaceFactory
    {
        /// <inheritdoc/>
        public IRenderSurface Create(int width, int height) => new FakeSurface(width, height);
    }
}
