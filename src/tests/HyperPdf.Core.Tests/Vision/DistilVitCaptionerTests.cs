// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Vision;

namespace HyperPdf.Core.Tests.Vision;

/// <summary>Tests describing a picture, with a model made by hand so none has to be downloaded.</summary>
public sealed class DistilVitCaptionerTests
{
    /// <summary>The sides of the picture.</summary>
    private const int Side = 8;

    /// <summary>The bytes of a pixel.</summary>
    private const int PixelBytes = 4;

    /// <summary>The most tokens of a long caption, with the one that starts it.</summary>
    private const int Maximum = 10;

    /// <summary>The words follow each other until the model ends the caption, and a model that never ends is stopped.</summary>
    /// <param name="first">The token after the start.</param>
    /// <param name="last">The token after the last word.</param>
    /// <param name="maximum">The most tokens.</param>
    /// <param name="caption">The caption.</param>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(1, TinyCaptionModel.EndToken, Maximum, "A dog")]
    [Arguments(1, 1, TinyCaptionModel.Tokens, "A doga")]
    [Arguments(TinyCaptionModel.EndToken, 1, Maximum, null)]
    public async Task DescribesAPicture(int first, int last, int maximum, string? caption, CancellationToken token)
    {
        const int Dog = 2;
        var folder = Directory.CreateTempSubdirectory("hyperpdf-captions-");
        try
        {
            TinyCaptionModel.Write(folder.FullName, [first, Dog, last, 0], maximum);
            using var captioner = new DistilVitCaptioner(folder.FullName);
            var before = captioner.IsLoaded;

            var described = captioner.Describe(new byte[Side * Side * PixelBytes], Side, Side, token);

            await Assert.That(described).IsEqualTo(caption);
            await Assert.That(before).IsFalse();
            await Assert.That(captioner.IsLoaded).IsTrue();
        }
        finally
        {
            folder.Delete(true);
        }
    }

    /// <summary>A model with a file missing is not loaded, a cancelled description stops, and nothing is described after the app is done with it.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task StopsWhenItCannotGoOn()
    {
        var folder = Directory.CreateTempSubdirectory("hyperpdf-captions-");
        var picture = new byte[Side * Side * PixelBytes];
        try
        {
            TinyCaptionModel.Write(folder.FullName, [1, 1, 1, 1], Maximum);
            var captioner = new DistilVitCaptioner(folder.FullName);
            await Assert.That(() => captioner.Describe(picture, Side, Side, new(true))).Throws<OperationCanceledException>();
            captioner.Dispose();
            await Assert.That(() => captioner.Describe(picture, Side, Side, CancellationToken.None)).Throws<ObjectDisposedException>();

            File.Delete(Path.Combine(folder.FullName, DistilVitModel.DecoderFile));
            using var broken = new DistilVitCaptioner(folder.FullName);
            await Assert.That(() => broken.Describe(picture, Side, Side, CancellationToken.None)).ThrowsException();
            await Assert.That(broken.IsLoaded).IsFalse();
        }
        finally
        {
            folder.Delete(true);
        }
    }
}
