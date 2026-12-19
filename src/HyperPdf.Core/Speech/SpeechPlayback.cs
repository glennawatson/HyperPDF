// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperCodecs.Platform.Audio;
using HyperPdf.Core.Reactive;
using ReactiveUI.Primitives;

namespace HyperPdf.Core.Speech;

/// <summary>Plays a spoken sentence through the shared streaming sound output.</summary>
public static class SpeechPlayback
{
    /// <summary>The channels of a spoken sentence.</summary>
    private const int Mono = 1;

    /// <summary>Plays a clip and ends once it has been heard.</summary>
    /// <param name="output">The sound output.</param>
    /// <param name="audio">The clip.</param>
    /// <returns>A cold signal that plays the clip for each subscriber; unsubscribing stops the sound.</returns>
    public static IObservable<RxVoid> Play(IStreamingAudioOutput output, SpeechAudio audio)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(audio);

        // Waiting for the clip to be heard blocks, so it gets a thread of its own rather than holding a pool thread.
        return DedicatedThread.Run(
            "HyperPdf speech",
            token =>
            {
                PlayBlocking(output, audio, token);
                return RxVoid.Default;
            });
    }

    /// <summary>Writes the clip, waits for what the device still holds to be heard, then closes the stream.</summary>
    /// <param name="output">The sound output.</param>
    /// <param name="audio">The clip.</param>
    /// <param name="cancellationToken">Stops the clip; the sound not yet heard is thrown away.</param>
    private static void PlayBlocking(IStreamingAudioOutput output, SpeechAudio audio, CancellationToken cancellationToken)
    {
        if (!output.Start(audio.SampleRate, Mono))
        {
            return;
        }

        try
        {
            if (output.Write(audio.Samples, cancellationToken))
            {
                _ = cancellationToken.WaitHandle.WaitOne(output.Latency);
            }
        }
        finally
        {
            // Stopping closes the token's wait handle, which can end a write or the wait with an exception, so the sound not yet heard is
            // thrown away here, whichever way the clip ended, and not only when the wait came back normally.
            if (cancellationToken.IsCancellationRequested)
            {
                output.Flush();
            }

            output.Close();
        }
    }
}
