// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using HyperCodecs;
using HyperCodecs.Platform.Audio;
using HyperCodecs.Platform.Video;
using HyperPdf.Core.Platform;

namespace HyperPdf.Platform.MacOS;

/// <summary>
/// The macOS desktop: the light or dark appearance and accent colour, the Finder, the Dock's recent items, and printing through CUPS and Preview's print dialog.
/// Documents opened from the Finder arrive through the Cocoa window's open-file events.
/// </summary>
[DebuggerDisplay("MacPlatform: {Name}")]
public sealed class MacPlatform : IDesktopPlatform
{
    /// <summary>The application name, used for the data folder.</summary>
    private const string ApplicationName = "HyperPDF";

    /// <summary>Initializes a new instance of the <see cref="MacPlatform"/> class.</summary>
    public MacPlatform() => RecentDocuments = new MacRecentDocumentStore(Path.Combine(DataDirectory, "recent.json"));

    /// <summary>Gets the app's data folder, <c>~/Library/Application Support/HyperPDF</c>.</summary>
    public static string DataDirectory { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support", ApplicationName);

    /// <inheritdoc/>
    public string Name => "macOS";

    /// <inheritdoc/>
    public IDesktopThemeSource? ThemeSource { get; } = new MacThemeSource();

    /// <inheritdoc/>
    public IFileManagerLauncher FileManager { get; } = new FinderFileManagerLauncher();

    /// <inheritdoc/>
    public IRecentDocumentStore RecentDocuments { get; }

    /// <inheritdoc/>
    public IPrintService Printer { get; } = new MacPrintService();

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IStreamingAudioOutput CreateStreamingAudioOutput() => PlatformAudioOutputs.Create() ?? NullStreamingAudioOutput.Instance;

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public VideoDecoder? CreateVideoDecoder(MediaTrack track) => PlatformVideoDecoders.Create(track);
}
