// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Core.Layout;

namespace HyperPdf.Desktop;

/// <summary>A pop-up over the pages, ready to open.</summary>
/// <param name="Popover">The panel.</param>
/// <param name="Bindings">What keeps it bound, released when it closes.</param>
/// <param name="Dismiss">Puts away what it showed, after the user closed it, given how they closed it.</param>
/// <param name="Anchor">The place in the window it belongs to, or <see langword="null"/> for where the pointer is.</param>
[DebuggerDisplay("PagePopupContent")]
internal sealed record PagePopupContent(Popover Popover, IDisposable Bindings, Action<PopupDismissal> Dismiss, LayoutRect? Anchor);
