// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.TestAssets;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.Editing;

namespace HyperPdf.Engine.Tests;

/// <summary>Checks that a document the library changed shows the change to the viewer.</summary>
public sealed class DocumentMetadataAfterLibraryEditTests
{
    /// <summary>The document's title, author, subject and keywords change through the library, and the viewer reads them back.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task SetMetadata_ChangesTheDetailsTheViewerReadsBack()
    {
        using var test = new HyperPdfTestDocument(TestPdf.Create(1));

        PdfDocumentMetadataEditing.SetMetadata(
            test.Document.Library,
            new PdfMetadataEdit { Title = "A new title", Author = "Someone", Subject = "What it is about", Keywords = "one, two" });
        var metadata = test.Document.GetMetadata();

        await Assert.That(metadata.Title).IsEqualTo("A new title");
        await Assert.That(metadata.Author).IsEqualTo("Someone");
        await Assert.That(metadata.Subject).IsEqualTo("What it is about");
        await Assert.That(metadata.Keywords).IsEqualTo("one, two");
    }
}
