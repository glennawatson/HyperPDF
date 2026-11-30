// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.ViewModels.Output;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks local file and page workflows with a real PDF engine.</summary>
public sealed class BatchOutputFileTests
{
    /// <summary>Checks a saved action creates a new PDF without replacing an earlier run or the source.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task BatchActionLeavesSourceAndExistingOutputAlone(CancellationToken token)
    {
        using var test = new TestServices();
        var source = test.CreateDocument("batch.pdf", 1);
        var recipe = new BatchActionRecipe(BatchActionRecipe.CurrentVersion, true, false, false, false);
        var before = await File.ReadAllBytesAsync(source, token);

        var first = await BatchActions.ProcessAsync(test.Services.Engine, source, test.Directory, recipe, token);
        var output = Path.Combine(test.Directory, "batch-processed.pdf");
        var saved = await File.ReadAllBytesAsync(output, token);
        var second = await BatchActions.ProcessAsync(test.Services.Engine, source, test.Directory, recipe, token);

        await Assert.That(first).IsNull();
        await Assert.That(second).IsNull();
        await Assert.That(File.Exists(Path.Combine(test.Directory, "batch-processed-2.pdf"))).IsTrue();
        await Assert.That((await File.ReadAllBytesAsync(output, token)).AsSpan().SequenceEqual(saved)).IsTrue();
        await Assert.That((await File.ReadAllBytesAsync(source, token)).AsSpan().SequenceEqual(before)).IsTrue();
    }
}
