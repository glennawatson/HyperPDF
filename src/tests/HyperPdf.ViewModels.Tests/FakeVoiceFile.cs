// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Settings;
using HyperPdf.Core.Speech;

namespace HyperPdf.ViewModels.Tests;

/// <summary>A voice that is ready only while its one file is in the voice folder, as the voices that run on the computer are.</summary>
/// <param name="speech">Speaks, and records what was asked for.</param>
/// <param name="path">The voice's file.</param>
[DebuggerDisplay("FakeVoiceFile: ready {IsReady}")]
internal sealed class FakeVoiceFile(FakeSpeech speech, string path) : ISpeechEngine
{
    /// <summary>The size of a voice's file.</summary>
    internal const int Bytes = 64;

    /// <inheritdoc/>
    public string Name => speech.Name;

    /// <inheritdoc/>
    public bool IsReady => File.Exists(path);

    /// <inheritdoc/>
    public SpeechVoice[] Voices => speech.Voices;

    /// <inheritdoc/>
    public IObservable<SpeechAudio> Synthesize(string text, string voiceId, float speed) => speech.Synthesize(text, voiceId, speed);

    /// <inheritdoc/>
    public void Dispose()
    {
        // The file is the test folder's, and the voice holds nothing else.
    }

    /// <summary>Gets the files a voice needs.</summary>
    /// <param name="settings">The settings that choose the voice.</param>
    /// <returns>The one file.</returns>
    internal static SpeechModelFile[] FilesFor(AppSettings settings) =>
        [new(new("https://example.com/voice"), $"{settings.SpeechEngine}.voice", Bytes, string.Empty)];
}
