// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.TestAssets;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.Objects;
using ReactiveUI.Primitives;

namespace HyperPdf.Engine.Tests;

/// <summary>Checks that saving through the app's editor tells the user when a trap network was removed.</summary>
public sealed class TrapNetworkSaveTests
{
    /// <summary>The note's position across the page.</summary>
    private const float NoteX = 100;

    /// <summary>The note's position down the page.</summary>
    private const float NoteY = 100;

    /// <summary>The note's colour as 0xRRGGBB.</summary>
    private const uint NoteColor = 0xFFD966;

    /// <summary>The index of the page without a trap network.</summary>
    private const int SecondPage = 1;

    /// <summary>The page list naming only the first page.</summary>
    private static readonly int[] FirstPage = [0];

    /// <summary>Adding a note to the trapped page removes its out of date network and the save report says so.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task NoteOnTrappedPageReportsRemovedNetwork()
    {
        using var source = new HyperPdfTestDocument(TrapNetworkPdf.Build(TrapNetworkPdf.Versioned));
        var editor = DocumentFeature<IAnnotationEditor>.Cast(source.Document)!;
        _ = editor.AddNote(0, new(NoteX, NoteY), "Check the red box", NoteColor);
        var report = new DocumentSaveReport();
        await using var output = new MemoryStream();

        var saved = await editor.SaveToStream(output, report).ToTask();

        await Assert.That(saved).IsTrue();
        await Assert.That(report.TrapNetworkWarnings).Count().IsEqualTo(1);
        await Assert.That(report.TrapNetworkWarnings[0]).Contains("page 1");
        using var copy = PdfDocumentReader.Open(output.ToArray(), null);
        await Assert.That(HasTrapNetwork(copy)).IsFalse();
    }

    /// <summary>Extracting a trapped page whose network is out of date reports the warning through the page manager.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ExtractReportsLeftOutNetwork()
    {
        using var source = new HyperPdfTestDocument(TrapNetworkPdf.Build(TrapNetworkPdf.Dated("D:20210101000000Z")));
        var manager = HyperPdf.Engine.HyperPdfDocumentPageManagement.GetPageManager(source.Document);
        var report = new PageEditReport();
        await using var output = new MemoryStream();

        await manager.Extract(FirstPage, output, report).ToTask();

        await Assert.That(report.TrapNetworkWarnings).Count().IsEqualTo(1);
        await Assert.That(report.TrapNetworkWarnings[0]).Contains("The trap network of page 1 was not copied");
    }

    /// <summary>A note on another page keeps the network, and the report has no warning.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task NoteOnOtherPageKeepsNetwork()
    {
        using var source = new HyperPdfTestDocument(TrapNetworkPdf.Build(TrapNetworkPdf.Versioned));
        var editor = DocumentFeature<IAnnotationEditor>.Cast(source.Document)!;
        _ = editor.AddNote(SecondPage, new(NoteX, NoteY), "A note elsewhere", NoteColor);
        var report = new DocumentSaveReport();
        await using var output = new MemoryStream();

        var saved = editor.Save(output, report);

        await Assert.That(saved).IsTrue();
        await Assert.That(report.TrapNetworkWarnings).IsEmpty();
        using var copy = PdfDocumentReader.Open(output.ToArray(), null);
        await Assert.That(HasTrapNetwork(copy)).IsTrue();
    }

    /// <summary>Determines whether the first page still lists a trap network annotation.</summary>
    /// <param name="document">The saved document.</param>
    /// <returns><see langword="true"/> when the first page has a /TrapNet annotation.</returns>
    private static bool HasTrapNetwork(PdfDocument document)
    {
        if (PdfDocumentPages.GetPage(document, 0).Dictionary.GetArray(KnownName.Annots) is not { } annotations)
        {
            return false;
        }

        for (var i = 0; i < annotations.Count; i++)
        {
            if (annotations.GetDictionary(i)?.IsName(KnownName.Subtype, KnownName.TrapNet) == true)
            {
                return true;
            }
        }

        return false;
    }
}
