// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdf.TestAssets;

namespace HyperPdf.Engine.Tests;

/// <summary>Tests what the app lists when two versions of a document differ: pages added, taken out, moved and turned, and words changed.</summary>
public sealed class DocumentComparisonsTests
{
    /// <summary>The words of the first page.</summary>
    private const string First = "alpha bravo charlie delta echo foxtrot";

    /// <summary>The words of the second page.</summary>
    private const string Second = "golf hotel india juliett kilo lima";

    /// <summary>The words of the third page.</summary>
    private const string Third = "mike november oscar papa quebec romeo";

    /// <summary>The words on each page.</summary>
    private const int Words = 6;

    /// <summary>A page taken out is listed with all its words gone, and one put in with all its words new.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task PagesTakenOutAndPutInAreListed(CancellationToken token)
    {
        var removed = await CompareAsync(Document(string.Empty, First, Second, Third), Document(string.Empty, First, Third), token);
        var added = await CompareAsync(Document(string.Empty, First, Third), Document(string.Empty, First, Second, Third), token);

        var gone = removed.Pages.Single();
        var come = added.Pages.Single();
        await Assert.That(gone is { Kind: DocumentPageChangeKind.Deleted, BeforePage: 1, AfterPage: -1, WordsAdded: 0, WordsRemoved: Words }).IsTrue();
        await Assert.That(come is { Kind: DocumentPageChangeKind.Inserted, BeforePage: -1, AfterPage: 1, WordsAdded: Words, WordsRemoved: 0 }).IsTrue();
    }

    /// <summary>A copy of a page put beside it is listed as the later of the two.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task ACopiedPageIsTheLaterOne(CancellationToken token)
    {
        var report = await CompareAsync(Document(string.Empty, First, Second), Document(string.Empty, First, First, Second), token);

        var copy = report.Pages.Single();
        await Assert.That(copy is { Kind: DocumentPageChangeKind.Inserted, AfterPage: 1, WordsAdded: Words }).IsTrue();
    }

    /// <summary>A page in another place is listed as moved.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task AMovedPageIsListed(CancellationToken token)
    {
        var report = await CompareAsync(Document(string.Empty, First, Second, Third), Document(string.Empty, Third, First, Second), token);

        var moved = report.Pages.Single(static page => page.Kind == DocumentPageChangeKind.Moved);
        await Assert.That(moved.BeforePage).IsNotEqualTo(moved.AfterPage);
        await Assert.That(moved.WordsAdded + moved.WordsRemoved).IsEqualTo(0);
    }

    /// <summary>A changed word is counted and the place it is in marked, and a turned page is listed even with the same words.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task ChangedWordsAndTurnedPagesAreListed(CancellationToken token)
    {
        var words = await CompareAsync(Document(string.Empty, First), Document(string.Empty, First.Replace("charlie", "sierra", StringComparison.Ordinal)), token);
        var turned = await CompareAsync(Document(string.Empty, First), Document("/Rotate 180", First), token);

        var changed = words.Pages.Single();
        await Assert.That(changed is { Kind: DocumentPageChangeKind.Changed, WordsAdded: 1, WordsRemoved: 1 }).IsTrue();
        await Assert.That(changed.LookChange).IsGreaterThan(0);
        await Assert.That(changed.ChangedRegions.Count).IsGreaterThan(0);
        await Assert.That(turned.Pages.Single().RotationChanged).IsTrue();
    }

    /// <summary>A changed title is listed with both its values.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task AChangedTitleIsListed(CancellationToken token)
    {
        var report = await CompareAsync(Titled("Draft"), Titled("Final"), token);

        var change = report.Metadata.Single();
        await Assert.That(change.Before).IsEqualTo("Draft");
        await Assert.That(change.After).IsEqualTo("Final");
        await Assert.That(report.Pages).IsEmpty();
    }

    /// <summary>A document closed before it is compared gives an empty report.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task AClosedDocumentHasNoDifferences(CancellationToken token)
    {
        using var before = new HyperPdfTestDocument(Document(string.Empty, First));
        using var after = new HyperPdfTestDocument(Document(string.Empty, Second));
        after.Document.Dispose();

        var report = await DocumentFeature<IDocumentComparer>.Get(before.Document)!.CompareAsync(after.Document, token);

        await Assert.That(report!.Pages).IsEmpty();
    }

    /// <summary>Compares two documents.</summary>
    /// <param name="before">The first version.</param>
    /// <param name="after">The second version.</param>
    /// <param name="token">Cancels the comparison.</param>
    /// <returns>What differs.</returns>
    private static async Task<DocumentComparisonReport> CompareAsync(byte[] before, byte[] after, CancellationToken token)
    {
        using var first = new HyperPdfTestDocument(before);
        using var second = new HyperPdfTestDocument(after);
        return (await DocumentFeature<IDocumentComparer>.Get(first.Document)!.CompareAsync(second.Document, token))!;
    }

    /// <summary>Makes a document of one page with a title.</summary>
    /// <param name="title">The title.</param>
    /// <returns>The document.</returns>
    private static byte[] Titled(string title) => MiniPdf.BuildWithTrailer($"/Info << /Title ({title}) >>", Objects(string.Empty, [First]));

    /// <summary>Makes a document with a line of words on each page.</summary>
    /// <param name="entries">More entries of each page's dictionary.</param>
    /// <param name="pages">The words of each page.</param>
    /// <returns>The document.</returns>
    private static byte[] Document(string entries, params string[] pages) => MiniPdf.Build(Objects(entries, pages));

    /// <summary>Makes the objects of a document with a line of words on each page.</summary>
    /// <param name="entries">More entries of each page's dictionary.</param>
    /// <param name="pages">The words of each page.</param>
    /// <returns>The objects, in order.</returns>
    private static string[] Objects(string entries, string[] pages)
    {
        // Objects 1 to 3 are the catalog, the page tree and the font; each page then takes two: itself and its content.
        const int FirstPage = 4;
        const int EachPage = 2;
        var kids = string.Join(' ', pages.Select(static (_, i) => $"{FirstPage + (i * EachPage)} 0 R"));
        var objects = new List<string>
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            $"<< /Type /Pages /Kids [{kids}] /Count {pages.Length} >>",
            "<< /Font << /F1 << /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >> >> >>",
        };
        foreach (var words in pages)
        {
            objects.Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 400 200] /Resources 3 0 R /Contents {objects.Count + EachPage} 0 R {entries} >>");
            objects.Add(MiniPdf.Stream(string.Empty, $"BT /F1 18 Tf 20 100 Td ({words}) Tj ET"));
        }

        return [.. objects];
    }
}
