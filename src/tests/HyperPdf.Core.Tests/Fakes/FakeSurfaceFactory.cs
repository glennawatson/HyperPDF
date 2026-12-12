// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPresentation.Core.Rendering;

namespace HyperPdf.Core.Tests.Fakes;

/// <summary>Creates <see cref="FakeSurface"/> instances.</summary>
internal sealed class FakeSurfaceFactory : IRenderSurfaceFactory
{
    /// <inheritdoc/>
    public IRenderSurface Create(int width, int height) => new FakeSurface(width, height);
}
