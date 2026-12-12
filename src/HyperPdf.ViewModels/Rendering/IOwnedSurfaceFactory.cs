// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPresentation.Core.Rendering;

namespace HyperPdf.ViewModels.Rendering;

/// <summary>A tile factory whose owner releases the graphics resources it shares between tiles.</summary>
public interface IOwnedSurfaceFactory : IRenderSurfaceFactory, IDisposable;
