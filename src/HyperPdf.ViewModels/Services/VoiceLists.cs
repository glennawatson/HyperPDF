// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Settings;
using HyperPdf.Core.Speech;
using HyperPdf.Http.Speech;
using HyperPdf.Speech.Kokoro;
using HyperPdf.Speech.Melo;

namespace HyperPdf.ViewModels.Services;

/// <summary>Gathers the voices of the speech engines.</summary>
internal static class VoiceLists
{
    /// <summary>Lists the voices of every engine, each with the engine that speaks it.</summary>
    /// <returns>The voices.</returns>
    internal static SpeechVoiceChoice[] ListAllVoices()
    {
        var all = new List<SpeechVoiceChoice>();
        AddVoices(all, SpeechEngineChoice.OnDevice, "MeloTTS", MeloModel.Voices);
        AddVoices(all, SpeechEngineChoice.Kokoro, "Kokoro", KokoroModel.Voices);
        AddVoices(all, SpeechEngineChoice.Azure, "Azure", AzureSpeechEngine.AzureVoices);
        return [.. all];
    }

    /// <summary>Adds the voices of one engine.</summary>
    /// <param name="all">Receives the voices.</param>
    /// <param name="engine">The engine.</param>
    /// <param name="name">The engine's name.</param>
    /// <param name="voices">The engine's voices.</param>
    private static void AddVoices(List<SpeechVoiceChoice> all, SpeechEngineChoice engine, string name, SpeechVoice[] voices)
    {
        foreach (var voice in voices)
        {
            all.Add(new(engine, name, voice));
        }
    }
}
