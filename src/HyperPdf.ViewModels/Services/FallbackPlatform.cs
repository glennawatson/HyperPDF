// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Platform;

namespace HyperPdf.ViewModels.Services;

/// <summary>
/// A desktop with no integration: the app's own colours, no file manager, no shared recent list, no printing, and
/// every launch its own window. Used on platforms without an implementation, and by tests.
/// </summary>
[DebuggerDisplay("FallbackPlatform: {Name}")]
public sealed class FallbackPlatform : IDesktopPlatform
{
    /// <inheritdoc/>
    public string Name => UiText.Get("None");

    /// <inheritdoc/>
    public IDesktopThemeSource? ThemeSource => null;

    /// <inheritdoc/>
    public IFileManagerLauncher FileManager { get; } = new NullFileManagerLauncher();

    /// <inheritdoc/>
    public IRecentDocumentStore RecentDocuments { get; } = new NullRecentDocumentStore();

    /// <inheritdoc/>
    public IPrintService Printer { get; } = new NullPrintService();
}
