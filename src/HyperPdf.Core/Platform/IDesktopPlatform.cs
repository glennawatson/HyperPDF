// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperCodecs;
using HyperCodecs.Platform.Audio;

namespace HyperPdf.Core.Platform;

/// <summary>
/// Everything HyperPDF asks of the desktop it runs on: its colours, file manager, recent documents, printing and
/// the single running window. KDE Plasma is the first implementation; other desktops add their own.
/// </summary>
public interface IDesktopPlatform
{
    /// <summary>Gets the desktop's name, for diagnostics.</summary>
    string Name { get; }

    /// <summary>Gets the desktop's colour scheme and font, or <see langword="null"/> when it publishes none.</summary>
    IDesktopThemeSource? ThemeSource { get; }

    /// <summary>Gets the file manager launcher.</summary>
    IFileManagerLauncher FileManager { get; }

    /// <summary>Gets the shared list of recently used documents.</summary>
    IRecentDocumentStore RecentDocuments { get; }

    /// <summary>Gets the print service.</summary>
    IPrintService Printer { get; }

    /// <summary>Creates the sound output that media and Read Aloud play through; dispose it when done.</summary>
    /// <returns>The output, which reports whether sound can be played; platforms without a streaming output return one that never plays.</returns>
    IStreamingAudioOutput CreateStreamingAudioOutput() => NullStreamingAudioOutput.Instance;

    /// <summary>Creates the decoder of a picture track; platforms with decoders of their own override it, and the others get the managed ones.</summary>
    /// <param name="track">The picture track.</param>
    /// <returns>The decoder, or <see langword="null"/> when none can decode the track; dispose it when done.</returns>
    VideoDecoder? CreateVideoDecoder(MediaTrack track) => VideoDecoders.Create(track);

    /// <summary>Gets the window activation token the launcher handed this process, if any.</summary>
    /// <returns>The token.</returns>
    string? GetLaunchActivationToken();

    /// <summary>Asks an already running instance to open documents.</summary>
    /// <param name="request">The documents and activation token.</param>
    /// <returns>A cold signal giving <see langword="true"/> once when a running instance took the request, so this process can exit.</returns>
    IObservable<bool> TryForward(OpenRequest request);

    /// <summary>Claims the single running window for this process.</summary>
    /// <returns>A cold signal giving the claim once, or <see langword="null"/> when the desktop has no such mechanism or another process holds it.</returns>
    IObservable<ISingleInstance?> TryClaimSingleInstance();
}
