// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Microsoft.ML.OnnxRuntime;

namespace HyperPdf.Speech.Melo;

/// <summary>The two loaded ONNX sessions.</summary>
/// <param name="Synthesizer">The synthesizer session.</param>
/// <param name="Bert">The BERT session.</param>
internal readonly record struct MeloSessions(InferenceSession Synthesizer, InferenceSession Bert);
