// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text;
using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.Core.Forms;
using HyperPdf.TestAssets;
using HyperPdfLibrary.Interchange;
using HyperPdfLibrary.Objects;

namespace HyperPdf.Engine.Tests;

/// <summary>Tests for <see cref="HyperPdfFormDataExporterService"/>.</summary>
public sealed class HyperPdfFormDataExporterServiceTests
{
    /// <summary>The start of every FDF file.</summary>
    private const string FdfMark = "%FDF";

    /// <summary>The left and bottom edge of a test note.</summary>
    private const int NoteStart = 10;

    /// <summary>The right and top edge of a test note.</summary>
    private const int NoteEnd = 30;

    /// <summary>A form's answers come out as an FDF file and as an XFDF file, and the importer reads its own FDF back.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task Export_WritesFdfAndXfdfThatImportBack()
    {
        using var test = new HyperPdfTestDocument(TestPdf.CreateForm());
        var exporter = DocumentFeature<IFormDataExporter>.Cast(test.Document)!;
        var importer = DocumentFeature<IFormDataImporter>.Cast(test.Document)!;

        var fdf = exporter.Export(FormDataFormat.Fdf);
        var xfdf = Encoding.UTF8.GetString(exporter.Export(FormDataFormat.Xfdf));
        var imported = importer.Import(fdf);

        await Assert.That(Encoding.ASCII.GetString(fdf, 0, FdfMark.Length)).IsEqualTo(FdfMark);
        await Assert.That(xfdf).Contains("<xfdf");
        await Assert.That(xfdf).Contains("<field");
        await Assert.That(imported.Succeeded).IsTrue();
    }

    /// <summary>Comment interchange imports editable notes and leaves the form answers alone.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task CommentsImportWithoutChangingFormAnswers(CancellationToken token)
    {
        using var test = new HyperPdfTestDocument(TestPdf.CreateForm());
        var comments = DocumentFeature<ICommentDataExchange>.Cast(test.Document)!;
        var form = DocumentFeature<IFormDataExporter>.Cast(test.Document)!;
        var before = FdfReader.Read(form.Export(FormDataFormat.Fdf)).Fields[0];
        var incoming = new PdfInterchangeData();
        incoming.Fields.Add(new(before.Name, ["changed by a different tool"]));
        incoming.Annotations.Add(new("Text") { Page = 0, Name = "review-1", Contents = "Review this", Rect = new PdfRectangle(NoteStart, NoteStart, NoteEnd, NoteEnd) });

        var applied = comments.Import(FdfWriter.Write(incoming), token);
        var exported = FdfReader.Read(comments.Export(token));
        var after = FdfReader.Read(form.Export(FormDataFormat.Fdf)).Fields[0];

        await Assert.That(applied.Problem).IsNull();
        await Assert.That(applied.Applied).IsEqualTo(1);
        await Assert.That(exported.Fields).IsEmpty();
        await Assert.That(exported.Annotations.Single().Contents).IsEqualTo("Review this");
        await Assert.That(after.Values).IsEquivalentTo(before.Values);
    }

    /// <summary>Refuses comments that name a different PDF and leaves the destination unchanged.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task CommentsFromAnotherPdfAreRefused(CancellationToken token)
    {
        using var test = new HyperPdfTestDocument(TestPdf.CreateForm());
        var store = test.Document.Document.Objects;
        var fileId = PdfValue.FromString("this PDF"u8.ToArray());
        store.Trailer.Set(KnownName.ID, PdfValue.FromArray(new(store, [fileId, fileId])));
        var comments = DocumentFeature<ICommentDataExchange>.Get(test.Document)!;
        var incoming = new PdfInterchangeData { OriginalId = Convert.ToHexString("another PDF"u8) };
        incoming.Annotations.Add(new("Text") { Page = 0, Contents = "Other document", Rect = new PdfRectangle(NoteStart, NoteStart, NoteEnd, NoteEnd) });

        var result = comments.Import(FdfWriter.Write(incoming), token);

        await Assert.That(result.Problem).Contains("different PDF");
        await Assert.That(result.Applied).IsEqualTo(0);
        await Assert.That(FdfReader.Read(comments.Export(token)).Annotations).IsEmpty();
    }
}
