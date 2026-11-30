// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.ViewModels.Finding;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks local file and page workflows with a real PDF engine.</summary>
public sealed class FolderTextIndexTests
{
    /// <summary>A word in the test documents.</summary>
    private const string SearchWord = "quick";

    /// <summary>Checks an index is discarded after the source file changes.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task FolderIndexReadsOnlyCurrentFiles(CancellationToken token)
    {
        using var test = new TestServices();
        var source = test.CreateDocument("index.pdf", 1);
        var index = Path.Combine(test.Directory, "index");

        var saved = await FolderTextIndex.BuildAsync(test.Services.Engine, index, source, token);
        var current = await FolderTextIndex.ReadAsync(index, source, token);
        await File.AppendAllTextAsync(source, "\n", token);
        var changed = await FolderTextIndex.ReadAsync(index, source, token);

        await Assert.That(saved).IsTrue();
        await Assert.That(current?.Single()).Contains(SearchWord);
        await Assert.That(changed).IsNull();
    }
}
