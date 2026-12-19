// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.ViewModels.Tests;

/// <summary>Tests how the parts of a document are worded and where choosing one goes.</summary>
public sealed class DocumentPartTextTests
{
    /// <summary>The name of the part.</summary>
    private const string Chapter = "Chapter";

    /// <summary>The last page of the part, counting from zero.</summary>
    private const int LastPage = 2;

    /// <summary>The pages a part covers are put into words, counting from one.</summary>
    /// <param name="start">The first page's index.</param>
    /// <param name="end">The last page's index.</param>
    /// <param name="words">The words.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(null, null, "")]
    [Arguments(3, null, "Page 4")]
    [Arguments(3, 1, "Page 4")]
    [Arguments(1, 2, "Pages 2 to 3")]
    public async Task PagesAreWorded(int? start, int? end, string words) =>
        await Assert.That(DocumentPartText.DescribePages(start, end)).IsEqualTo(words);

    /// <summary>A part that only groups others goes to the first page inside it, and is read with its pages and details.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task PartGoesToItsFirstPage()
    {
        var empty = new PartItemViewModel(new("Empty", string.Empty, null, null, []), []);
        var chapter = new PartItemViewModel(new(Chapter, "Author: Ada", 1, LastPage, []), []);
        var group = new PartItemViewModel(new("Book", string.Empty, null, null, []), [empty, chapter]);

        await Assert.That(empty.TargetPage).IsNull();
        await Assert.That(empty.SpokenName).IsEqualTo("Empty");
        await Assert.That(group.TargetPage).IsEqualTo(1);
        await Assert.That(chapter.SpokenName).IsEqualTo("Chapter, Pages 2 to 3. Author: Ada");
    }
}
