// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.Buffers.Binary;
using HyperCodecs.Audio;
using HyperPdfLibrary.Media;

namespace HyperPdf.Engine;

/// <summary>Puts the samples of a PDF sound object in the order and sign a WAVE file holds, and writes that file.</summary>
internal static class HyperPdfSoundWave
{
    /// <summary>The encoding of samples held as signed numbers.</summary>
    private const string SignedEncoding = "Signed";

    /// <summary>The bits in a byte.</summary>
    private const int BitsPerByte = 8;

    /// <summary>The bits of a 16 bit sample.</summary>
    private const int SixteenBits = 16;

    /// <summary>The bytes of a 16 bit sample.</summary>
    private const int SampleBytes = 2;

    /// <summary>The sign bit of an 8 bit sample.</summary>
    private const byte SignFlip8 = 0x80;

    /// <summary>The sign bit of a 16 bit sample.</summary>
    private const ushort SignFlip16 = 0x8000;

    /// <summary>Room for the headers of a WAVE file, for the first allocation.</summary>
    private const int HeaderRoom = 128;

    /// <summary>Determines whether a sound's samples can be written as a WAVE file.</summary>
    /// <param name="sound">The sound.</param>
    /// <returns><see langword="true"/> when the encoding, compression and sample size are ones this class can write.</returns>
    internal static bool CanWrite(PdfSound sound) =>
        string.IsNullOrEmpty(sound.Compression) && sound.Channels > 0 && FormatOf(sound) is not null && sound.Rate > 0;

    /// <summary>Writes a sound as a WAVE file.</summary>
    /// <param name="sound">The sound, which <see cref="CanWrite"/> accepts.</param>
    /// <param name="samples">The decoded samples, which are changed in place and belong to the caller.</param>
    /// <param name="destination">Receives the file.</param>
    /// <exception cref="NotSupportedException"><see cref="CanWrite"/> does not accept the sound.</exception>
    internal static void Write(PdfSound sound, Span<byte> samples, Stream destination)
    {
        var format = FormatOf(sound) ?? throw new NotSupportedException("The sound's samples cannot be written as a WAVE file.");
        var frame = sound.Channels * (sound.BitsPerSample / BitsPerByte);

        // A sound that was cut off in the middle of a frame is written up to the last whole one.
        var whole = samples[..(samples.Length - (samples.Length % frame))];
        Convert(sound, whole);
        var file = new ArrayBufferWriter<byte>(HeaderRoom + whole.Length);
        WaveEncoder.Encode(whole, new((int)sound.Rate, sound.Channels, format), file, CancellationToken.None);
        destination.Write(file.WrittenSpan);
    }

    /// <summary>Gets how a WAVE file holds a sound's samples.</summary>
    /// <param name="sound">The sound.</param>
    /// <returns>The format, or <see langword="null"/> when it cannot be written.</returns>
    private static WaveSampleFormat? FormatOf(PdfSound sound) => sound switch
    {
        { Encoding: "Raw" or SignedEncoding, BitsPerSample: BitsPerByte } => WaveSampleFormat.Pcm8,
        { Encoding: "Raw" or SignedEncoding, BitsPerSample: SixteenBits } => WaveSampleFormat.Pcm16,
        { Encoding: "muLaw", BitsPerSample: BitsPerByte } => WaveSampleFormat.MuLaw,
        { Encoding: "ALaw", BitsPerSample: BitsPerByte } => WaveSampleFormat.ALaw,
        _ => null,
    };

    /// <summary>Puts samples in the byte order and sign WAVE expects.</summary>
    /// <param name="sound">The sound.</param>
    /// <param name="samples">The samples as the PDF stores them: unsigned or signed, most significant byte first. They are changed in place.</param>
    private static void Convert(PdfSound sound, Span<byte> samples)
    {
        var signed = sound.Encoding == SignedEncoding;
        if (sound.BitsPerSample == BitsPerByte)
        {
            // WAVE holds 8 bit samples unsigned; the G.711 codes are the same in both.
            for (var i = 0; signed && i < samples.Length; i++)
            {
                samples[i] ^= SignFlip8;
            }

            return;
        }

        // 16 bit samples: WAVE holds them as signed values with the least significant byte first.
        for (var i = 0; i + 1 < samples.Length; i += SampleBytes)
        {
            var value = BinaryPrimitives.ReadUInt16BigEndian(samples[i..]);
            BinaryPrimitives.WriteUInt16LittleEndian(samples[i..], signed ? value : (ushort)(value ^ SignFlip16));
        }
    }
}
