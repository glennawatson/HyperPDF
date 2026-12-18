// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Attachments;
using HyperPdfLibrary.Portfolio;

namespace HyperPdf.Engine.Tests;

/// <summary>Checks how a PDF portfolio's collection data orders and describes the files the attachments panel lists.</summary>
public sealed class PortfolioViewTests
{
    /// <summary>The key of the file name in the schema and the sort keys.</summary>
    private const string FileKey = "F";

    /// <summary>The key of the author field.</summary>
    private const string AuthorKey = "Author";

    /// <summary>The key of the number field.</summary>
    private const string CountKey = "Count";

    /// <summary>The key of a field the portfolio hides.</summary>
    private const string HiddenKey = "Hidden";

    /// <summary>The key of a field with no column name.</summary>
    private const string UnnamedKey = "Unnamed";

    /// <summary>The column name of the file name.</summary>
    private const string TitleColumn = "Document title";

    /// <summary>The view that asks for details.</summary>
    private const string DetailsView = "D";

    /// <summary>The text subtype of a field.</summary>
    private const string TextSubtype = "S";

    /// <summary>The number subtype of a field.</summary>
    private const string NumberSubtype = "N";

    /// <summary>The first file name.</summary>
    private const string FileA = "a.txt";

    /// <summary>The second file name.</summary>
    private const string FileB = "b.txt";

    /// <summary>The third file name.</summary>
    private const string FileC = "c.txt";

    /// <summary>The last file name alphabetically.</summary>
    private const string FileZ = "z.txt";

    /// <summary>A file name in the middle of the alphabet.</summary>
    private const string FileM = "m.txt";

    /// <summary>The place of a file listed third.</summary>
    private const int Third = 2;

    /// <summary>The place of a file listed fourth.</summary>
    private const int Fourth = 3;

    /// <summary>The place of a column with the third rank.</summary>
    private const int ThirdColumn = 2;

    /// <summary>The place of a column with the fourth rank.</summary>
    private const int FourthColumn = 3;

    /// <summary>An attachment index that no attachment has.</summary>
    private const int MissingIndex = 7;

    /// <summary>The folder id of the folder two levels down.</summary>
    private const int DeepFolder = 2;

    /// <summary>A sort by the file name, ascending, is the order the files are listed in.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Apply_SortedByName_ListsTheFilesInNameOrder()
    {
        var attachments = Attachments(FileB, FileA, FileC);
        var portfolio = Portfolio([Field(FileKey, TextSubtype, TitleColumn, 0, true)], [new(FileKey, true)], null, null, Item(0, FileB), Item(1, FileA), Item(Third, FileC));

        HyperPdfPortfolioView.Apply(portfolio, attachments);

        await Assert.That(attachments[1].PortfolioOrder).IsEqualTo(0);
        await Assert.That(attachments[0].PortfolioOrder).IsEqualTo(1);
        await Assert.That(attachments[Third].PortfolioOrder).IsEqualTo(Third);
    }

    /// <summary>A descending sort reverses the order, and a number field sorts as numbers, not text.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Apply_DescendingNumberField_SortsAsNumbersHighestFirst()
    {
        var attachments = Attachments(FileA, FileB, FileC);
        var portfolio = Portfolio(
            [Field(CountKey, NumberSubtype, CountKey, 1, true)],
            [new(CountKey, false)],
            null,
            null,
            Item(0, FileA, fields: Values(CountKey, "9")),
            Item(1, FileB, fields: Values(CountKey, "10")),
            Item(Third, FileC, fields: Values(CountKey, "2")));

        HyperPdfPortfolioView.Apply(portfolio, attachments);

        await Assert.That(attachments[1].PortfolioOrder).IsEqualTo(0);
        await Assert.That(attachments[0].PortfolioOrder).IsEqualTo(1);
        await Assert.That(attachments[Third].PortfolioOrder).IsEqualTo(Third);
    }

    /// <summary>A file with no value for the sort key is listed after those with one, and ties are broken by name.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Apply_MissingValueAndTies_GoAfterAndByName()
    {
        var attachments = Attachments(FileM, FileA, FileZ, FileB);
        var portfolio = Portfolio(
            [Field(AuthorKey, TextSubtype, AuthorKey, 1, true)],
            [new(AuthorKey, true)],
            null,
            null,
            Item(0, FileM),
            Item(1, FileA, fields: Values(AuthorKey, "Ann")),
            Item(Third, FileZ, fields: Values(AuthorKey, "Ann")),
            Item(Fourth, FileB, fields: Values(AuthorKey, "Bob")));

        HyperPdfPortfolioView.Apply(portfolio, attachments);

        await Assert.That(attachments[1].PortfolioOrder).IsEqualTo(0);
        await Assert.That(attachments[Third].PortfolioOrder).IsEqualTo(1);
        await Assert.That(attachments[Fourth].PortfolioOrder).IsEqualTo(Third);
        await Assert.That(attachments[0].PortfolioOrder).IsEqualTo(Fourth);
    }

    /// <summary>A number field holding text that is not a number falls back to comparing the text.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Apply_NumberFieldWithText_ComparesAsText()
    {
        var attachments = Attachments(FileA, FileB);
        var portfolio = Portfolio(
            [Field(CountKey, NumberSubtype, CountKey, 1, true)],
            [new(CountKey, true)],
            null,
            null,
            Item(0, FileA, fields: Values(CountKey, "beta")),
            Item(1, FileB, fields: Values(CountKey, "alpha")));

        HyperPdfPortfolioView.Apply(portfolio, attachments);

        await Assert.That(attachments[1].PortfolioOrder).IsEqualTo(0);
        await Assert.That(attachments[0].PortfolioOrder).IsEqualTo(1);
    }

    /// <summary>The details line names the folder and the visible fields, hides fields marked hidden, and is empty when there is nothing to show.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Apply_FoldersAndVisibleFields_AreWrittenAsDetails()
    {
        var attachments = Attachments(FileA, FileB, FileC);
        var year = Folder(DeepFolder, "2024");
        var reports = Folder(1, "Reports", year);
        var root = Folder(0, string.Empty, reports);
        PdfPortfolioField[] schema =
        [
            Field(FileKey, TextSubtype, TitleColumn, 0, true),
            Field(AuthorKey, TextSubtype, AuthorKey, 1, true),
            Field(HiddenKey, TextSubtype, HiddenKey, ThirdColumn, false),
            Field(UnnamedKey, TextSubtype, string.Empty, FourthColumn, true),
        ];
        var values = new Dictionary<string, string> { [AuthorKey] = "Ann", [HiddenKey] = "secret", [UnnamedKey] = "x" };
        var portfolio = Portfolio(schema, [], root, null, Item(0, FileA, DeepFolder, values), Item(1, FileB, 1), Item(Third, FileC));

        HyperPdfPortfolioView.Apply(portfolio, attachments);

        await Assert.That(attachments[0].PortfolioDetails).IsEqualTo("Folder: Reports/2024; Author: Ann; Unnamed: x");
        await Assert.That(attachments[1].PortfolioDetails).IsEqualTo("Folder: Reports");
        await Assert.That(attachments[Third].PortfolioDetails).IsNull();
    }

    /// <summary>The file the portfolio opens first is marked, ignoring case, and others are not.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Apply_InitialDocument_IsMarkedIgnoringCase()
    {
        var attachments = Attachments(FileA, FileB);
        var portfolio = Portfolio([Field(FileKey, TextSubtype, TitleColumn, 0, true)], [], null, "B.TXT", Item(0, FileA), Item(1, FileB));

        HyperPdfPortfolioView.Apply(portfolio, attachments);

        await Assert.That(attachments[0].IsPortfolioInitial).IsFalse();
        await Assert.That(attachments[1].IsPortfolioInitial).IsTrue();
    }

    /// <summary>A file the collection describes with an attachment index that does not exist is skipped, and a file it does not describe stays unlisted.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Apply_ItemsOutsideTheAttachments_AreSkipped()
    {
        var attachments = Attachments(FileA, FileB);
        var portfolio = Portfolio([Field(FileKey, TextSubtype, TitleColumn, 0, true)], [], null, null, Item(0, FileA), Item(MissingIndex, "gone.txt"), Item(-1, "negative.txt"));

        HyperPdfPortfolioView.Apply(portfolio, attachments);

        await Assert.That(attachments[0].PortfolioOrder).IsEqualTo(0);
        await Assert.That(attachments[1].PortfolioOrder).IsEqualTo(-1);
    }

    /// <summary>The summary says the view, the number of files and the file to show first.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Summarise_ReportsTheViewTheCountAndTheInitialFile()
    {
        var portfolio = Portfolio([], [], null, FileA, Item(0, FileA), Item(1, FileB));

        var summary = HyperPdfPortfolioView.Summarise(portfolio);

        await Assert.That(summary.View).IsEqualTo(DetailsView);
        await Assert.That(summary.FileCount).IsEqualTo(Third);
        await Assert.That(summary.InitialFile).IsEqualTo(FileA);
        await Assert.That(summary.IsHidden).IsFalse();
    }

    /// <summary>Makes attachments with the given names, in index order.</summary>
    /// <param name="names">The file names.</param>
    /// <returns>The attachments.</returns>
    private static DocumentAttachment[] Attachments(params string[] names) =>
        [.. names.Select(static (name, index) => new DocumentAttachment(index, name, 1))];

    /// <summary>Makes a schema field.</summary>
    /// <param name="key">The key.</param>
    /// <param name="subtype">The subtype, such as S for text or N for a number.</param>
    /// <param name="name">The column name.</param>
    /// <param name="order">The column's place.</param>
    /// <param name="visible">Whether the column is shown.</param>
    /// <returns>The field.</returns>
    private static PdfPortfolioField Field(string key, string subtype, string name, int order, bool visible) => new(key, subtype, name, order, visible, false);

    /// <summary>Makes a folder.</summary>
    /// <param name="id">The folder id.</param>
    /// <param name="name">The folder name.</param>
    /// <param name="children">The folders inside it.</param>
    /// <returns>The folder.</returns>
    private static PdfPortfolioFolder Folder(int id, string name, params PdfPortfolioFolder[] children) => new(id, name, string.Empty, null, null, [], children);

    /// <summary>Makes the field values of a file with one field.</summary>
    /// <param name="key">The field's key.</param>
    /// <param name="value">The value.</param>
    /// <returns>The values.</returns>
    private static Dictionary<string, string> Values(string key, string value) => new() { [key] = value };

    /// <summary>Makes a file of the portfolio.</summary>
    /// <param name="index">The attachment index.</param>
    /// <param name="name">The file name.</param>
    /// <param name="folder">The folder id, or null for the root.</param>
    /// <param name="fields">The field values.</param>
    /// <returns>The item.</returns>
    private static PdfPortfolioItem Item(int index, string name, int? folder = null, Dictionary<string, string>? fields = null) => new(index, name, folder, fields ?? []);

    /// <summary>Makes a portfolio.</summary>
    /// <param name="schema">The fields.</param>
    /// <param name="sort">The sort keys.</param>
    /// <param name="root">The folder tree, or null.</param>
    /// <param name="initial">The file to show first, or null.</param>
    /// <param name="items">The files.</param>
    /// <returns>The portfolio.</returns>
    private static PdfPortfolio Portfolio(PdfPortfolioField[] schema, PdfPortfolioSort[] sort, PdfPortfolioFolder? root, string? initial, params PdfPortfolioItem[] items) =>
        new(schema, sort, initial, DetailsView, null!, root!, items);
}
