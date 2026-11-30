// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdf.Engine;
using HyperPdf.ViewModels.Output;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks that batch failures affect one file and cancellation stops the run.</summary>
public sealed class BatchActionsTests
{
    /// <summary>The first document in the batch fails before it opens.</summary>
    private const string Unreadable = "unreadable.pdf";

    /// <summary>Records a failure for one file and still saves the next PDF.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task MalformedPdfDoesNotStopTheBatch(CancellationToken token)
    {
        using var test = new TestServices();
        var bad = test.CreateDocument(Unreadable, "Invalid PDF"u8.ToArray());
        var good = test.CreateDocument("good.pdf", 1);
        using var batch = new BatchActionsViewModel(test.Services) { RemoveMetadata = true, Optimize = false };
        using var files = batch.InputsInteraction.RegisterHandler(context => context.SetOutput([bad, good]));
        using var folder = batch.OutputFolderInteraction.RegisterHandler(context => context.SetOutput(test.Directory));
        _ = await batch.ChooseInputsCommand.Execute().ToTask(token);
        _ = await batch.ChooseOutputFolderCommand.Execute().ToTask(token);

        _ = await batch.RunCommand.Execute().ToTask(token);

        await Assert.That(batch.Results[0]).Contains("could not be read or processed");
        await Assert.That(batch.Results[^1]).Contains("saved");
        await Assert.That(File.Exists(Path.Combine(test.Directory, "good-processed.pdf"))).IsTrue();
        await Assert.That(Directory.GetFiles(test.Directory, "*.tmp")).IsEmpty();
    }

    /// <summary>Propagates user cancellation before the first file is opened.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task CancelledFileIsNotReportedAsFailed(CancellationToken token)
    {
        using var test = new TestServices();
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(token);
        await cancel.CancelAsync();
        var recipe = new BatchActionRecipe(BatchActionRecipe.CurrentVersion, true, false, false, false);

        _ = await Assert.ThrowsAsync<OperationCanceledException>(() => BatchActions.ProcessAsync(test.Services.Engine, Unreadable, test.Directory, recipe, cancel.Token));
    }

    /// <summary>Lets an unexpected engine fault reach the command's error handler.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task UnexpectedEngineErrorPropagates(CancellationToken token)
    {
        using var test = new TestServices();
        var engine = new FailingEngine();
        var recipe = new BatchActionRecipe(BatchActionRecipe.CurrentVersion, true, false, false, false);

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => BatchActions.ProcessAsync(engine, Unreadable, test.Directory, recipe, token));
    }

    /// <summary>Explains why a run stopped and keeps its completed files and results.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task UnexpectedErrorShowsStoppedStatus(CancellationToken token)
    {
        using var test = new TestServices(new FailingEngine());
        var first = test.CreateDocument("first.pdf", 1);
        var fault = Path.Combine(test.Directory, Unreadable);
        var last = test.CreateDocument("last.pdf", 1);
        using var batch = new BatchActionsViewModel(test.Services) { RemoveMetadata = true, Optimize = false };
        using var files = batch.InputsInteraction.RegisterHandler(context => context.SetOutput([first, fault, last]));
        using var folder = batch.OutputFolderInteraction.RegisterHandler(context => context.SetOutput(test.Directory));
        _ = await batch.ChooseInputsCommand.Execute().ToTask(token);
        _ = await batch.ChooseOutputFolderCommand.Execute().ToTask(token);

        _ = await batch.RunCommand.Execute().ToTask(token);

        await Assert.That(await TestWait.UntilAsync(() => !batch.IsRunning).WaitAsync(token)).IsTrue();
        await Assert.That(batch.Status).Contains("Stopped after an unexpected error.");
        await Assert.That(batch.Results.Single()).Contains("first.pdf");
        await Assert.That(File.Exists(Path.Combine(test.Directory, "first-processed.pdf"))).IsTrue();
        await Assert.That(File.Exists(Path.Combine(test.Directory, "last-processed.pdf"))).IsFalse();
    }

    /// <summary>Fails at file selection for one name and opens other files normally.</summary>
    private sealed class FailingEngine : IDocumentEngine
    {
        /// <summary>The engine handling the remaining files.</summary>
        private readonly HyperPdfEngine _engine = new();

        /// <inheritdoc/>
        public string Name => _engine.Name;

        /// <inheritdoc/>
        public bool CanOpen(string path) => Path.GetFileName(path) == Unreadable
            ? throw new InvalidOperationException("Unexpected engine error.")
            : _engine.CanOpen(path);

        /// <inheritdoc/>
        public IDocument Open(string path, string? password) => _engine.Open(path, password);
    }
}
