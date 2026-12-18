// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Geometry;

namespace HyperPdf.Engine.Tests;

/// <summary>Checks the picture stamps and picture signatures written onto a page.</summary>
public sealed class ImageAnnotationTests
{
    /// <summary>The side of the test picture, in pixels.</summary>
    private const int Side = 2;

    /// <summary>The bytes in one BGRA pixel.</summary>
    private const int PixelBytes = 4;

    /// <summary>The left edge of the picture's box.</summary>
    private const float Left = 50F;

    /// <summary>The top edge of the picture's box.</summary>
    private const float Top = 60F;

    /// <summary>The side of the picture's box, in points.</summary>
    private const float Extent = 40F;

    /// <summary>A page number that the document does not have.</summary>
    private const int MissingPage = 99;

    /// <summary>A stamp of a picture is added, and the next one takes the next index.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task AddImageStamp_WithAPicture_AddsAnAnnotation()
    {
        using var test = new HyperPdfTestDocument(1);
        var editor = DocumentFeature<IAnnotationEditor>.Get(test.Document)!;

        var first = editor.AddImageStamp(0, Box(), Pixels(), Side, Side);
        var second = editor.AddImageStamp(0, Box(), Pixels(), Side, Side);

        await Assert.That(first).IsGreaterThanOrEqualTo(0);
        await Assert.That(second).IsEqualTo(first + 1);
    }

    /// <summary>A stamp with no size, too few pixels or a missing page adds nothing.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task AddImageStamp_WithBadInput_AddsNothing()
    {
        using var test = new HyperPdfTestDocument(1);
        var editor = DocumentFeature<IAnnotationEditor>.Get(test.Document)!;

        await Assert.That(editor.AddImageStamp(0, Box(), Pixels(), 0, Side)).IsEqualTo(-1);
        await Assert.That(editor.AddImageStamp(0, Box(), Pixels(), Side, 0)).IsEqualTo(-1);
        await Assert.That(editor.AddImageStamp(0, Box(), new byte[PixelBytes], Side, Side)).IsEqualTo(-1);
        await Assert.That(editor.AddImageStamp(MissingPage, Box(), Pixels(), Side, Side)).IsEqualTo(-1);
    }

    /// <summary>A signature made of a picture is added as an annotation.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task AddImageSignature_WithAPicture_AddsAnAnnotation()
    {
        using var test = new HyperPdfTestDocument(1);
        var editor = DocumentFeature<IImageSignatureEditor>.Get(test.Document)!;

        var index = editor.AddImageSignature(0, Box(), Pixels(), Side, Side);

        await Assert.That(index).IsGreaterThanOrEqualTo(0);
    }

    /// <summary>A signature on a page that does not exist adds nothing.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task AddImageSignature_OnAMissingPage_ReturnsMinusOne()
    {
        using var test = new HyperPdfTestDocument(1);
        var editor = DocumentFeature<IImageSignatureEditor>.Get(test.Document)!;

        await Assert.That(editor.AddImageSignature(MissingPage, Box(), Pixels(), Side, Side)).IsEqualTo(-1);
    }

    /// <summary>A signature with an empty size or box is refused.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task AddImageSignature_WithNoSizeOrBox_IsRefused()
    {
        using var test = new HyperPdfTestDocument(1);
        var editor = DocumentFeature<IImageSignatureEditor>.Get(test.Document)!;

        await Assert.That(() => editor.AddImageSignature(0, Box(), Pixels(), 0, Side)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => editor.AddImageSignature(0, Box(), Pixels(), Side, 0)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => editor.AddImageSignature(0, new(Left, Top, 0, Extent), Pixels(), Side, Side)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => editor.AddImageSignature(0, new(Left, Top, Extent, 0), Pixels(), Side, Side)).Throws<ArgumentOutOfRangeException>();
    }

    /// <summary>A signature whose pixels do not fill its size is refused.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task AddImageSignature_WithTheWrongPixelCount_IsRefused()
    {
        using var test = new HyperPdfTestDocument(1);
        var editor = DocumentFeature<IImageSignatureEditor>.Get(test.Document)!;

        await Assert.That(() => editor.AddImageSignature(0, Box(), new byte[PixelBytes], Side, Side)).Throws<ArgumentException>();
    }

    /// <summary>Makes the box a picture is drawn in.</summary>
    /// <returns>The box.</returns>
    private static PageRect Box() => new(Left, Top, Extent, Extent);

    /// <summary>Makes the pixels of a small opaque picture.</summary>
    /// <returns>The BGRA pixels.</returns>
    private static byte[] Pixels() => [.. Enumerable.Repeat((byte)0x80, Side * Side * PixelBytes)];
}
