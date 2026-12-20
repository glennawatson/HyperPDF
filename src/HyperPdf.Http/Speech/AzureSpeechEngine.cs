// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using HyperPdf.Core.Speech;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Concurrency;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Http.Speech;

/// <summary>
/// Reads aloud with Azure AI Speech's neural voices, using the person's own key and region, through Refit. Nothing is
/// sent until the person turns it on and enters their key; the text of each sentence is sent to their Azure resource.
/// </summary>
[DebuggerDisplay("AzureSpeechEngine: {Name}")]
public sealed class AzureSpeechEngine : ISpeechEngine
{
    /// <summary>The settings.</summary>
    private readonly AzureSpeechSettings _settings;

    /// <summary>The HTTP client, owned when created here.</summary>
    private readonly HttpClient _httpClient;

    /// <summary>Whether this engine created the HTTP client.</summary>
    private readonly bool _ownsClient;

    /// <summary>The Refit client, created when first used.</summary>
    private IAzureSpeechApi? _api;

    /// <summary>Initializes a new instance of the <see cref="AzureSpeechEngine"/> class.</summary>
    /// <param name="settings">The person's key and region.</param>
    public AzureSpeechEngine(AzureSpeechSettings settings)
        : this(settings, new HttpClient(), true)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="AzureSpeechEngine"/> class with an HTTP client the caller owns.</summary>
    /// <param name="settings">The person's key and region.</param>
    /// <param name="httpClient">The HTTP client.</param>
    public AzureSpeechEngine(AzureSpeechSettings settings, HttpClient httpClient)
        : this(settings, httpClient, false)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="AzureSpeechEngine"/> class.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="httpClient">The HTTP client.</param>
    /// <param name="ownsClient">Whether to dispose the client.</param>
    private AzureSpeechEngine(AzureSpeechSettings settings, HttpClient httpClient, bool ownsClient)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(httpClient);
        _settings = settings;
        _httpClient = httpClient;
        _ownsClient = ownsClient;
    }

    /// <summary>Gets the voices offered: a few of Azure's most natural English neural voices.</summary>
    public static SpeechVoice[] AzureVoices { get; } =
    [
        new("en-US-AvaMultilingualNeural", "Ava", "American English, expressive"),
        new("en-US-AndrewMultilingualNeural", "Andrew", "American English, warm"),
        new("en-GB-SoniaNeural", "Sonia", "British English, clear"),
        new("en-GB-RyanNeural", "Ryan", "British English, relaxed"),
        new("en-AU-NatashaNeural", "Natasha", "Australian English, friendly"),
    ];

    /// <inheritdoc/>
    public string Name => "Azure AI Speech (your key)";

    /// <inheritdoc/>
    public bool IsReady => _settings.IsComplete;

    /// <inheritdoc/>
    public SpeechVoice[] Voices => AzureVoices;

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_ownsClient)
        {
            _httpClient.Dispose();
        }
    }

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">Thrown when no key or region is set.</exception>
    public IObservable<SpeechAudio> Synthesize(string text, string voiceId, float speed)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Signal.Defer(() =>
        {
            if (!IsReady)
            {
                return Signal.Throw<SpeechAudio>(new InvalidOperationException("Enter an Azure Speech key and region in Preferences first."));
            }

            var api = _api ??= RefitClients.CreateAzureSpeechApi(_httpClient, _settings.Region);
            return Signal.Using(
                () => SsmlDocument.Build(text, voiceId, speed),
                ssml => Signal.Using(
                    () => new ReadOnlyMemoryContent(ssml.Bytes),
                    content =>
                    {
                        content.Headers.ContentType = new("application/ssml+xml");
                        return api.Synthesize(_settings.Key, content).WithHttpFailures()
                            .SelectMany(static response => Signal.Start(() => AzureSpeechReplies.ReadAudio(response), TaskPoolSequencer.Default));
                    }));
        });
    }
}
