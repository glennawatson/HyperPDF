// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Microsoft.ML.OnnxRuntime;

namespace HyperPdf.Vision;

/// <summary>The loaded sessions and settings.</summary>
/// <param name="Encoder">The picture encoder.</param>
/// <param name="Decoder">The caption decoder.</param>
/// <param name="Vocabulary">The token texts.</param>
/// <param name="Settings">How captions are generated.</param>
internal sealed record LoadedModel(InferenceSession Encoder, InferenceSession Decoder, CaptionVocabulary Vocabulary, GenerationSettings Settings) : IDisposable
{
    /// <inheritdoc/>
    public void Dispose()
    {
        Encoder.Dispose();
        Decoder.Dispose();
    }
}
