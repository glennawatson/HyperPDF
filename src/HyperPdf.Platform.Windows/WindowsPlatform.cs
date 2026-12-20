// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperCodecs.Platform.Audio;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Platform;
using HyperPdf.Platform.Windows.Printing;
using HyperPdf.Platform.Windows.Shell;
using HyperPdf.Platform.Windows.Theme;

namespace HyperPdf.Platform.Windows;

/// <summary>
/// The Windows desktop: light or dark mode and accent colour, File Explorer, the Jump List, printing through the spooler and the Windows print dialog, and sound through WASAPI.
/// </summary>
[DebuggerDisplay("WindowsPlatform: {Name}")]
public sealed class WindowsPlatform : IDesktopPlatform
{
    /// <summary>The application name, used for the data folder.</summary>
    private const string ApplicationName = "HyperPDF";

    /// <summary>Initializes a new instance of the <see cref="WindowsPlatform"/> class.</summary>
    /// <param name="engine">The engine that draws pages for printing.</param>
    public WindowsPlatform(IDocumentEngine engine)
    {
        ArgumentNullException.ThrowIfNull(engine);
        Printer = new WindowsPrintService(engine);
        RecentDocuments = new WindowsRecentDocumentStore(Path.Combine(DataDirectory, "recent.json"));
    }

    /// <summary>Gets the app's data folder, <c>%LOCALAPPDATA%\HyperPDF</c>.</summary>
    public static string DataDirectory { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ApplicationName);

    /// <inheritdoc/>
    public string Name => "Windows";

    /// <inheritdoc/>
    public IDesktopThemeSource? ThemeSource { get; } = new WindowsThemeSource();

    /// <inheritdoc/>
    public IFileManagerLauncher FileManager { get; } = new ExplorerFileManagerLauncher();

    /// <inheritdoc/>
    public IRecentDocumentStore RecentDocuments { get; }

    /// <inheritdoc/>
    public IPrintService Printer { get; }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IStreamingAudioOutput CreateStreamingAudioOutput() => PlatformAudioOutputs.Create() ?? NullStreamingAudioOutput.Instance;
}
