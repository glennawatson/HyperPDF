// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.ML.OnnxRuntime;

namespace HyperPdf.Vision;

/// <summary>Loads the captioning model and runs it.</summary>
internal static class CaptionInference
{
    /// <summary>The id of the token that starts a caption.</summary>
    private const long StartToken = 50_256;

    /// <summary>The most threads the model uses, so the rest of the app stays responsive.</summary>
    private const int MaximumThreads = 4;

    /// <summary>The processors left to the rest of the app.</summary>
    private const int ReservedProcessors = 2;

    /// <summary>Loads the sessions, the vocabulary and the generation settings.</summary>
    /// <param name="directory">The model folder.</param>
    /// <returns>The model.</returns>
    internal static LoadedModel Load(string directory)
    {
        var vocabulary = CaptionVocabulary.Parse(File.ReadAllBytes(Path.Combine(directory, DistilVitModel.VocabularyFile)));
        var settings = GenerationSettings.Parse(File.ReadAllBytes(Path.Combine(directory, DistilVitModel.GenerationFile)), vocabulary.Count);
        using var options = new SessionOptions { IntraOpNumThreads = Math.Clamp(Environment.ProcessorCount - ReservedProcessors, 1, MaximumThreads) };
        var encoder = new InferenceSession(Path.Combine(directory, DistilVitModel.EncoderFile), options);
        try
        {
            return new(encoder, new(Path.Combine(directory, DistilVitModel.DecoderFile), options), vocabulary, settings);
        }
        catch
        {
            encoder.Dispose();
            throw;
        }
    }

    /// <summary>Describes a prepared picture.</summary>
    /// <param name="model">The loaded model.</param>
    /// <param name="input">The prepared picture.</param>
    /// <param name="cancellationToken">Cancels between tokens.</param>
    /// <returns>The caption, or <see langword="null"/> when the model wrote nothing.</returns>
    internal static string? Caption(LoadedModel model, float[] input, CancellationToken cancellationToken)
    {
        using var run = new RunOptions();
        using var pixels = OrtValue.CreateTensorValueFromMemory(input, [1, ImagePreprocessor.Channels, ImagePreprocessor.Side, ImagePreprocessor.Side]);
        using var encoded = model.Encoder.Run(run, [model.Encoder.InputNames[0]], [pixels], [model.Encoder.OutputNames[0]]);
        List<long> ids = [StartToken];
        while (ids.Count < model.Settings.MaximumLength)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var next = ChooseNext(model, run, encoded[0], ids);
            if (next == model.Settings.EndToken)
            {
                break;
            }

            ids.Add(next);
        }

        if (ids.Count == 1)
        {
            return null;
        }

        var text = model.Vocabulary.Decode(CollectionsMarshal.AsSpan(ids)[1..]).Trim();
        return text.Length == 0 ? null : string.Concat(text[..1].ToUpper(CultureInfo.InvariantCulture), text.AsSpan(1));
    }

    /// <summary>Runs the decoder over the tokens so far and picks the most likely next token.</summary>
    /// <param name="model">The loaded model.</param>
    /// <param name="run">The run options.</param>
    /// <param name="encoded">The encoder's output.</param>
    /// <param name="ids">The tokens so far, starting with the start token.</param>
    /// <returns>The token.</returns>
    private static long ChooseNext(LoadedModel model, RunOptions run, OrtValue encoded, List<long> ids)
    {
        var tokens = ids.ToArray();
        using var idsValue = OrtValue.CreateTensorValueFromMemory(tokens, [1, tokens.Length]);
        using var outputs = model.Decoder.Run(run, ["input_ids", "encoder_hidden_states"], [idsValue, encoded], ["logits"]);
        var logits = outputs[0].GetTensorDataAsSpan<float>();
        return model.Settings.Pick(logits[((tokens.Length - 1) * (logits.Length / tokens.Length))..], tokens);
    }
}
