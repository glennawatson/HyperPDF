// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;
using HyperPdf.Core.Speech;

namespace HyperPdf.Http.Speech;

/// <summary>Reads the sound the Azure speech service answers with.</summary>
internal static class AzureSpeechReplies
{
    /// <summary>The sample rate of the requested output format.</summary>
    private const int Hertz = 24_000;

    /// <summary>Scales 16 bit samples to the range -1 to 1.</summary>
    private const float SampleScale = 1F / 32_768F;

    /// <summary>The longest region name accepted.</summary>
    private const int MaxRegionLength = 40;

    /// <summary>Determines whether a region name is safe to put in a host name.</summary>
    /// <param name="region">The region.</param>
    /// <returns><see langword="true"/> for lower case letters and digits only.</returns>
    internal static bool IsValidRegion(string region)
    {
        if (string.IsNullOrEmpty(region) || region.Length > MaxRegionLength)
        {
            return false;
        }

        foreach (var c in region)
        {
            if (!char.IsAsciiLetterLower(c) && !char.IsAsciiDigit(c))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Gets a region's text to speech endpoint.</summary>
    /// <param name="region">The region.</param>
    /// <returns>The endpoint.</returns>
    /// <exception cref="ArgumentException">Thrown when the region is not a valid name.</exception>
    internal static Uri EndpointFor(string region) =>
        IsValidRegion(region) ? new($"https://{region}.tts.speech.microsoft.com") : throw new ArgumentException("The region is not valid.", nameof(region));

    /// <summary>Converts 16 bit little endian PCM into samples.</summary>
    /// <param name="pcm">The PCM bytes.</param>
    /// <returns>The samples.</returns>
    internal static float[] ToSamples(ReadOnlySpan<byte> pcm)
    {
        var samples = GC.AllocateUninitializedArray<float>(pcm.Length / sizeof(short));
        ConvertSamples(pcm, samples);
        return samples;
    }

    /// <summary>Converts 16 bit little endian PCM into samples, a vector of them at a time where the machine allows.</summary>
    /// <param name="pcm">The PCM bytes; a trailing odd byte is ignored.</param>
    /// <param name="samples">Receives one sample for each pair of bytes.</param>
    internal static void ConvertSamples(ReadOnlySpan<byte> pcm, Span<float> samples)
    {
        var done = 0;
        if (BitConverter.IsLittleEndian && Vector.IsHardwareAccelerated)
        {
            var shorts = MemoryMarshal.Cast<byte, short>(pcm[..(samples.Length * sizeof(short))]);
            var width = Vector<short>.Count;
            for (; done <= samples.Length - width; done += width)
            {
                Vector.Widen(new Vector<short>(shorts[done..]), out var low, out var high);
                (Vector.ConvertToSingle(low) * SampleScale).CopyTo(samples[done..]);
                (Vector.ConvertToSingle(high) * SampleScale).CopyTo(samples[(done + Vector<float>.Count)..]);
            }
        }

        for (; done < samples.Length; done++)
        {
            samples[done] = BinaryPrimitives.ReadInt16LittleEndian(pcm[(done * sizeof(short))..]) * SampleScale;
        }
    }

    /// <summary>Reads the speech out of the service's response, on the calling thread.</summary>
    /// <param name="response">The response; it is disposed here.</param>
    /// <returns>The audio.</returns>
    internal static SpeechAudio ReadAudio(HttpResponseMessage response)
    {
        using (response)
        {
            _ = response.EnsureSuccessStatusCode();
            using var body = response.Content.ReadAsStream();
            using var pcm = new MemoryStream();
            body.CopyTo(pcm);
            return new(ToSamples(pcm.GetBuffer().AsSpan(0, (int)pcm.Length)), Hertz);
        }
    }
}
