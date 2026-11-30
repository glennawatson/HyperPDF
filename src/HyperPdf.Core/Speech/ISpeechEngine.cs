// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Core.Speech;

/// <summary>Turns text into speech. One sentence is spoken at a time; an engine is used by one reader at a time.</summary>
public interface ISpeechEngine : IDisposable
{
    /// <summary>Gets the engine's name, for example "On this computer (Kokoro)".</summary>
    string Name { get; }

    /// <summary>Gets a value indicating whether the engine can speak now, for example once its voice files are installed.</summary>
    bool IsReady { get; }

    /// <summary>Gets the voices.</summary>
    SpeechVoice[] Voices { get; }

    /// <summary>Speaks a piece of text into audio.</summary>
    /// <param name="text">The text, normally one sentence.</param>
    /// <param name="voiceId">The voice's id.</param>
    /// <param name="speed">The speed, 1 for normal.</param>
    /// <returns>A cold signal giving the audio once; unsubscribing cancels the work.</returns>
    IObservable<SpeechAudio> Synthesize(string text, string voiceId, float speed);
}
