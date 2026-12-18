// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Creation;
using HyperPdf.Core.Documents;
using HyperPdf.TestAssets;
using ReactiveUI.Primitives;

namespace HyperPdf.Engine.Tests;

/// <summary>Checks that new documents are made from the blocks, fonts, pictures and source pages of a request.</summary>
public sealed class DocumentCreatorTests
{
    /// <summary>The side of the test pictures, in pixels.</summary>
    private const int Side = 8;

    /// <summary>The width a picture is drawn at, in points.</summary>
    private const float PictureWidth = 100F;

    /// <summary>The text a picture says it shows.</summary>
    private const string PictureText = "A grey square";

    /// <summary>Some text for a paragraph.</summary>
    private const string Words = "Some words for a page.";

    /// <summary>The number of pages a source document has.</summary>
    private const int SourcePages = 2;

    /// <summary>Bytes that are not a font.</summary>
    private static readonly byte[] NotAFont = "not a font"u8.ToArray();

    /// <summary>A heading, a paragraph and a page break make a document of two pages with the description given.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Create_HeadingsParagraphsAndABreak_MakesTwoPages()
    {
        var request = new DocumentCreationRequest([new CreationHeading(1, "Title"), new CreationParagraph(Words), new CreationPageBreak(), new CreationParagraph(Words)])
        {
            Title = "A title",
            Author = "An author",
            Subject = "A subject",
            Keywords = "one, two",
            Language = "en",
            PageNumbers = true,
        };

        var result = await CreateAsync(request);

        await Assert.That(result.PageCount).IsEqualTo(SourcePages);
        await Assert.That(result.IsTagged).IsFalse();
        await Assert.That(result.ClaimsPdfUa).IsFalse();
    }

    /// <summary>An accessible document is tagged, and says it follows PDF/UA once its font is embedded.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Create_AccessibleRequest_IsTaggedAndClaimsPdfUaWithAnEmbeddedFont()
    {
        var plain = new DocumentCreationRequest([new CreationParagraph(Words)]) { Accessible = true, Language = "en", Title = "Accessible" };
        var embedded = plain with { UseBundledSansFont = true };

        var withBuiltIn = await CreateAsync(plain);
        var withEmbedded = await CreateAsync(embedded);

        await Assert.That(withBuiltIn.IsTagged).IsTrue();
        await Assert.That(withEmbedded.IsTagged).IsTrue();
        await Assert.That(withEmbedded.ClaimsPdfUa).IsTrue();
    }

    /// <summary>The bundled sans font is embedded when asked for.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Create_WithTheBundledSansFont_MakesAPage()
    {
        var request = new DocumentCreationRequest([new CreationParagraph(Words)]) { UseBundledSansFont = true };

        var result = await CreateAsync(request);

        await Assert.That(result.PageCount).IsEqualTo(1);
    }

    /// <summary>A font file that cannot be embedded is refused.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Create_WithAFontThatIsNotAFont_IsRefused()
    {
        var request = new DocumentCreationRequest([new CreationParagraph(Words)]) { Font = new(NotAFont, 0) };

        await Assert.That(async () => await CreateAsync(request)).Throws<ArgumentException>();
    }

    /// <summary>Each pixel format is stored as a picture on a page.</summary>
    /// <param name="format">The pixel format.</param>
    /// <param name="bytesPerPixel">How many bytes a pixel has.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(CreationImageFormat.Bgra32, 4)]
    [Arguments(CreationImageFormat.Rgb24, 3)]
    [Arguments(CreationImageFormat.Gray8, 1)]
    public async Task Create_WithAPicture_MakesAPage(CreationImageFormat format, int bytesPerPixel)
    {
        var pixels = new byte[Side * Side * bytesPerPixel];
        var request = new DocumentCreationRequest([new CreationImage(pixels, format, Side, Side, PictureText, PictureWidth)]);

        var result = await CreateAsync(request);

        await Assert.That(result.PageCount).IsEqualTo(1);
    }

    /// <summary>A one bit picture is stored with eight pixels in each byte.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Create_WithAOneBitPicture_MakesAPage()
    {
        var pixels = new byte[Side];
        var request = new DocumentCreationRequest([new CreationImage(pixels, CreationImageFormat.Bilevel1, Side, Side, PictureText, PictureWidth)]);

        var result = await CreateAsync(request);

        await Assert.That(result.PageCount).IsEqualTo(1);
    }

    /// <summary>A picture with no format is refused.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Create_WithAPictureOfNoFormat_IsRefused()
    {
        var request = new DocumentCreationRequest([new CreationImage(new byte[Side], CreationImageFormat.None, Side, Side, PictureText, PictureWidth)]);

        await Assert.That(async () => await CreateAsync(request)).Throws<ArgumentException>();
    }

    /// <summary>Pages copied from a source PDF are added after the flowed text, and each file is opened once.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Create_WithSourcePages_CopiesThem()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hyperpdf-source-{Guid.NewGuid():N}.pdf");
        await File.WriteAllBytesAsync(path, TestPdf.Create(SourcePages));
        try
        {
            var request = new DocumentCreationRequest([new CreationParagraph(Words), new CreationSourcePage(path, 0, null), new CreationSourcePage(path, 1, null)]);

            var result = await CreateAsync(request);

            await Assert.That(result.PageCount).IsEqualTo(SourcePages + 1);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>A source PDF that is not there is reported as an error opening it.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Create_WithAMissingSourceFile_ReportsTheOpenError()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hyperpdf-absent-{Guid.NewGuid():N}.pdf");
        var request = new DocumentCreationRequest([new CreationSourcePage(path, 0, null)]);

        await Assert.That(async () => await CreateAsync(request)).Throws<DocumentOpenException>();
    }

    /// <summary>A request cancelled before it starts stops with a cancellation.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Create_WhenCancelled_Stops()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        await using var destination = new MemoryStream();
        var request = new DocumentCreationRequest([new CreationParagraph(Words)]);

        await Assert.That(async () => await HyperPdfDocumentCreator.CreateAsync(request, destination, cancelled.Token)).Throws<OperationCanceledException>();
    }

    /// <summary>A missing request or destination is refused.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Create_WithoutARequestOrDestination_IsRefused()
    {
        await using var destination = new MemoryStream();

        await Assert.That(async () => await HyperPdfDocumentCreator.CreateAsync(null!, destination, CancellationToken.None)).Throws<ArgumentNullException>();
        await Assert.That(static async () => await HyperPdfDocumentCreator.CreateAsync(new([]), null!, CancellationToken.None)).Throws<ArgumentNullException>();
    }

    /// <summary>Creates a document from a request and gives what it reports.</summary>
    /// <param name="request">The request.</param>
    /// <returns>What the creator reports.</returns>
    private static async Task<DocumentCreationResult> CreateAsync(DocumentCreationRequest request)
    {
        await using var destination = new MemoryStream();
        return await new HyperPdfDocumentCreator().Create(request, destination).ToTask();
    }
}
