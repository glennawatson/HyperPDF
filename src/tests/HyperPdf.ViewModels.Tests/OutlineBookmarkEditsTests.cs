// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.TestAssets;
using HyperPdf.ViewModels.Sidebar;
using HyperPdfLibrary.Document;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Edits the bookmarks of a real document by object number, as the outline's side panel does.</summary>
public sealed class OutlineBookmarkEditsTests
{
    /// <summary>The object number of the first bookmark of the sample.</summary>
    private const int FirstBookmark = 6;

    /// <summary>The object number of the second bookmark of the sample.</summary>
    private const int SecondBookmark = 7;

    /// <summary>A number no bookmark of the sample has.</summary>
    private const int MissingBookmark = 99;

    /// <summary>Verifies that a bookmark added at the top level comes last and one added under a parent goes inside it.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task AddAsync_TopLevelAndUnderAParent_PlacesTheBookmarks(CancellationToken cancellationToken)
    {
        using var document = await PdfDocumentReader.OpenAsync(OpenHintSamples.CreateStyledOutline(), null, cancellationToken);

        await OutlineBookmarkEdits.AddAsync(document, 0, "Appendix", 0, cancellationToken);
        await OutlineBookmarkEdits.AddAsync(document, FirstBookmark, "Detail", 0, cancellationToken);

        var outline = await PdfDocumentNavigation.GetOutlineAsync(document, cancellationToken);
        await Assert.That(outline.Select(static item => item.Title)).IsEquivalentTo(["Red", "Plain", "Appendix"]);
        await Assert.That(outline[0].Children.Select(static item => item.Title)).IsEquivalentTo(["Detail"]);
    }

    /// <summary>Verifies that renaming changes only the chosen bookmark's title.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task RenameAsync_ChosenBookmark_ChangesItsTitle(CancellationToken cancellationToken)
    {
        using var document = await PdfDocumentReader.OpenAsync(OpenHintSamples.CreateStyledOutline(), null, cancellationToken);

        await OutlineBookmarkEdits.RenameAsync(document, SecondBookmark, "Summary", cancellationToken);

        var outline = await PdfDocumentNavigation.GetOutlineAsync(document, cancellationToken);
        await Assert.That(outline.Select(static item => item.Title)).IsEquivalentTo(["Red", "Summary"]);
    }

    /// <summary>Verifies that moving a bookmark under another takes it out of the top level.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task MoveAsync_UnderAnotherBookmark_NestsIt(CancellationToken cancellationToken)
    {
        using var document = await PdfDocumentReader.OpenAsync(OpenHintSamples.CreateStyledOutline(), null, cancellationToken);

        await OutlineBookmarkEdits.MoveAsync(document, SecondBookmark, FirstBookmark, OutlineBookmarkEdits.Append, cancellationToken);

        var outline = await PdfDocumentNavigation.GetOutlineAsync(document, cancellationToken);
        await Assert.That(outline.Select(static item => item.Title)).IsEquivalentTo(["Red"]);
        await Assert.That(outline[0].Children.Select(static item => item.Title)).IsEquivalentTo(["Plain"]);
    }

    /// <summary>Verifies that removing a bookmark removes the bookmarks below it too.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task RemoveAsync_BookmarkWithChildren_RemovesThemAll(CancellationToken cancellationToken)
    {
        using var document = await PdfDocumentReader.OpenAsync(OpenHintSamples.CreateStyledOutline(), null, cancellationToken);
        await OutlineBookmarkEdits.MoveAsync(document, SecondBookmark, FirstBookmark, OutlineBookmarkEdits.Append, cancellationToken);

        await OutlineBookmarkEdits.RemoveAsync(document, FirstBookmark, cancellationToken);

        var outline = await PdfDocumentNavigation.GetOutlineAsync(document, cancellationToken);
        await Assert.That(outline.Count).IsEqualTo(0);
    }

    /// <summary>Verifies that a bookmark that is no longer in the document is reported rather than guessed at.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task RenameAsync_BookmarkGone_ThrowsArgumentException(CancellationToken cancellationToken)
    {
        using var document = await PdfDocumentReader.OpenAsync(OpenHintSamples.CreateStyledOutline(), null, cancellationToken);

        await Assert.That(async () => await OutlineBookmarkEdits.RenameAsync(document, MissingBookmark, "Lost", cancellationToken)).Throws<ArgumentException>();
    }
}
