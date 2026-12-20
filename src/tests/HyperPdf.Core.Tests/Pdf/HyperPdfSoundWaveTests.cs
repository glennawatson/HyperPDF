// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers.Binary;
using HyperPdfLibrary.Media;

namespace HyperPdf.Engine.Tests;

/// <summary>Tests that the sounds in a PDF become WAVE files with their samples in the order and sign WAVE holds.</summary>
public sealed class HyperPdfSoundWaveTests
{
    /// <summary>The samples a second.</summary>
    private const double Rate = 8000;

    /// <summary>Where the format tag is in a WAVE file.</summary>
    private const int TagOffset = 20;

    /// <summary>Samples are turned from how the PDF stores them into how WAVE does, for each kind the app writes.</summary>
    /// <param name="encoding">The PDF's name for the kind of sample.</param>
    /// <param name="bits">The bits of a sample.</param>
    /// <param name="samples">The samples in the PDF, as hexadecimal.</param>
    /// <param name="tag">The WAVE format tag.</param>
    /// <param name="written">The samples in the file, as hexadecimal.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments("Raw", 8, "0080FF", (short)1, "0080FF")]
    [Arguments("Signed", 8, "007F80", (short)1, "80FF00")]
    [Arguments("Raw", 16, "80000001", (short)1, "00000180")]
    [Arguments("Signed", 16, "12348001", (short)1, "34120180")]
    [Arguments("Signed", 16, "123480", (short)1, "3412")]
    [Arguments("muLaw", 8, "0102", (short)7, "0102")]
    [Arguments("ALaw", 8, "0304", (short)6, "0304")]
    public async Task WritesTheSamplesAsWaveHoldsThem(string encoding, int bits, string samples, short tag, string written)
    {
        var sound = new PdfSound(Rate, 1, bits, encoding, null, null!);
        await using var file = new MemoryStream();

        HyperPdfSoundWave.Write(sound, Convert.FromHexString(samples), file);
        var bytes = file.ToArray();
        var data = bytes.AsSpan().IndexOf("data"u8);
        var length = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(data + sizeof(int)));

        await Assert.That(HyperPdfSoundWave.CanWrite(sound)).IsTrue();
        await Assert.That(BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(TagOffset))).IsEqualTo(tag);
        await Assert.That(Convert.ToHexString(bytes, data + sizeof(int) + sizeof(int), length)).IsEqualTo(written);
    }

    /// <summary>A sound that is compressed, has an unknown kind or size of sample, or no channels or rate is not written.</summary>
    /// <param name="rate">The samples a second.</param>
    /// <param name="channels">The channels.</param>
    /// <param name="bits">The bits of a sample.</param>
    /// <param name="encoding">The kind of sample.</param>
    /// <param name="compression">How the samples are compressed.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(Rate, 1, 8, "Raw", "ADPCM")]
    [Arguments(Rate, 1, 12, "Raw", null)]
    [Arguments(Rate, 1, 16, "muLaw", null)]
    [Arguments(Rate, 0, 8, "Raw", null)]
    [Arguments(0D, 1, 8, "Raw", null)]
    public async Task RefusesSoundsItCannotWrite(double rate, int channels, int bits, string encoding, string? compression) =>
        await Assert.That(HyperPdfSoundWave.CanWrite(new(rate, channels, bits, encoding, compression, null!))).IsFalse();

    /// <summary>Writing a sound that cannot be written fails rather than writing a damaged file.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task WritingAnUnknownSoundFails() =>
        await Assert.That(static () => HyperPdfSoundWave.Write(new(Rate, 1, 1, "Other", null, null!), [], Stream.Null)).Throws<NotSupportedException>();
}
