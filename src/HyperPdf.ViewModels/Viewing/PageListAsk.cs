// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Rendering;
using HyperPdf.ViewModels.Sidebar;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>What the page list shows.</summary>
/// <param name="Pages">The pages.</param>
/// <param name="Tone">The page tone.</param>
/// <param name="Shown">Whether the window shows the tab.</param>
internal readonly record struct PageListAsk(ThumbnailItemViewModel[] Pages, PageTone Tone, bool Shown);
