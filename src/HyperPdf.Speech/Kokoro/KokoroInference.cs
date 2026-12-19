// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Microsoft.ML.OnnxRuntime;

namespace HyperPdf.Speech.Kokoro;

/// <summary>Runs the Kokoro speech model.</summary>
internal static class KokoroInference
{
    /// <summary>The length of a voice's style vector.</summary>
    private const int StyleLength = 256;

    /// <summary>The padding tokens around each window, one at each end.</summary>
    private const int PadTokens = 2;

    /// <summary>Runs the model on one window of tokens.</summary>
    /// <param name="session">The session.</param>
    /// <param name="tokens">The tokens.</param>
    /// <param name="style">The voice's styles, one row of 256 per token count.</param>
    /// <param name="speed">The speed.</param>
    /// <param name="samples">The samples so far.</param>
    internal static void Infer(InferenceSession session, ReadOnlySpan<long> tokens, float[] style, float speed, List<float> samples)
    {
        var ids = new long[tokens.Length + PadTokens];
        ids[0] = KokoroVocabulary.Pad;
        tokens.CopyTo(ids.AsSpan(1));
        ids[^1] = KokoroVocabulary.Pad;

        // The voice pack has one style per phoneme count: n phonemes use row n - 1.
        var row = Math.Clamp(tokens.Length - 1, 0, (style.Length / StyleLength) - 1);
        var styleRow = style.AsSpan(row * StyleLength, StyleLength).ToArray();
        var inputNames = session.InputMetadata.ContainsKey("input_ids") ? "input_ids" : "tokens";
        using var idsValue = OrtValue.CreateTensorValueFromMemory(ids, [1, ids.Length]);
        using var styleValue = OrtValue.CreateTensorValueFromMemory(styleRow, [1, StyleLength]);
        using var speedValue = OrtValue.CreateTensorValueFromMemory(new[] { speed }, [1]);
        using var options = new RunOptions();
        using var outputs = session.Run(options, [inputNames, "style", "speed"], [idsValue, styleValue, speedValue], [session.OutputNames[0]]);
        samples.AddRange(outputs[0].GetTensorDataAsSpan<float>());
    }
}
