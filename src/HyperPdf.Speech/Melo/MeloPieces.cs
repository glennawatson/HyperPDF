// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using HyperPdf.Speech.English;

namespace HyperPdf.Speech.Melo;

/// <summary>Splits text into the pieces a voice speaks at once.</summary>
internal static class MeloPieces
{
    /// <summary>The longest piece of text read at once, in characters, as MeloTTS splits long text.</summary>
    private const int MaxPieceLength = 400;

    /// <summary>The level below which a sample counts as silence.</summary>
    private const float Quiet = 0.005F;

    /// <summary>The silence kept after speech, in seconds.</summary>
    private const double TrailingPause = 0.45;

    /// <summary>The characters MeloTTS drops before reading: brackets and double quotes.</summary>
    private static readonly SearchValues<char> Dropped = SearchValues.Create("<>()[]\"«»“”");

    /// <summary>
    /// Prepares text as MeloTTS does before its front end: words in camel case are split, quotes straightened, brackets
    /// dropped, then numbers, dates and symbols written out in lower case.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="british">Whether dates and spellings are British.</param>
    /// <returns>The prepared text.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static string Normalize(string text, bool british) => new(Normalize(text, british, new()));

    /// <summary>Prepares text using the caller's normalization buffers.</summary>
    /// <param name="text">The text.</param>
    /// <param name="british">Whether dates and spellings are British.</param>
    /// <param name="buffers">The buffers owned by the caller.</param>
    /// <returns>The prepared text; valid until the buffers are reused.</returns>
    internal static ReadOnlySpan<char> Normalize(string text, bool british, MeloNormalization buffers)
    {
        var builder = buffers.Input;
        builder.Clear();
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (i > 0 && char.IsAsciiLetterUpper(c) && char.IsAsciiLetterLower(text[i - 1]))
            {
                builder.Append(' ');
            }

            Append(builder, c);
        }

        var normalized = TextNormalizer.Normalize(builder.AsSpan(), british, buffers.Steps);
        buffers.Output.Clear();
        buffers.Output.AppendLowerInvariant(normalized);
        return buffers.Output.AsSpan();
    }

    /// <summary>Appends a character as MeloTTS reads it: brackets and double quotes dropped, single quotes straightened.</summary>
    /// <param name="builder">The text so far.</param>
    /// <param name="c">The character.</param>
    internal static void Append(SpokenText builder, char c)
    {
        if (!Dropped.Contains(c))
        {
            builder.Append(c is '‘' or '’' ? '\'' : c);
        }
    }

    /// <summary>Cuts long text into pieces of at most 400 characters at spaces.</summary>
    /// <param name="text">The text.</param>
    /// <param name="start">Where the next piece starts.</param>
    /// <returns>The piece's length.</returns>
    internal static int NextPiece(ReadOnlySpan<char> text, int start)
    {
        var remaining = text.Length - start;
        if (remaining <= MaxPieceLength)
        {
            return remaining;
        }

        var space = text.Slice(start + 1, MaxPieceLength).LastIndexOf(' ');
        return space >= 0 ? space + 1 : MaxPieceLength;
    }

    /// <summary>
    /// Finds where speech ends plus a natural pause. MeloTTS ends every reading with about 0.8 s of silence; Read Aloud
    /// adds its own pause between sentences, so the tail is cut to <see cref="TrailingPause"/> to keep pauses even.
    /// </summary>
    /// <param name="samples">The samples.</param>
    /// <param name="sampleRate">The sample rate.</param>
    /// <returns>How many samples to keep.</returns>
    internal static int Trimmed(List<float> samples, int sampleRate)
    {
        var span = CollectionsMarshal.AsSpan(samples);
        var last = span.Length - 1;
        while (last >= 0 && Math.Abs(span[last]) < Quiet)
        {
            last--;
        }

        return Math.Min(span.Length, last + 1 + (int)(TrailingPause * sampleRate));
    }

    /// <summary>Lines BERT's features up with the phones: each phone takes the feature of the token covering it.</summary>
    /// <param name="hidden">BERT's output, one row of 768 per token.</param>
    /// <param name="input">The model's input.</param>
    /// <returns>The features as one 768 by phone-count matrix.</returns>
    internal static float[] AlignFeatures(ReadOnlySpan<float> hidden, MeloInput input)
    {
        var phones = input.Phones.Count;
        var features = new float[MeloEngine.BertWidth * phones];
        var phone = 0;
        var counts = CollectionsMarshal.AsSpan(input.PhonesPerToken);
        for (var token = 0; token < counts.Length; token++)
        {
            var row = hidden.Slice(token * MeloEngine.BertWidth, MeloEngine.BertWidth);
            for (var n = 0; n < counts[token] && phone < phones; n++, phone++)
            {
                for (var d = 0; d < MeloEngine.BertWidth; d++)
                {
                    features[(d * phones) + phone] = row[d];
                }
            }
        }

        return features;
    }
}
