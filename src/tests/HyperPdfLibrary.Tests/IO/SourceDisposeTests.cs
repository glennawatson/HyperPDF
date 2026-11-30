// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Globalization;
using HyperPdfLibrary.Document;
using HyperPdfLibrary.IO;
using HyperPdfLibrary.Objects;
using HyperPdfLibrary.Tests.Robustness;

namespace HyperPdfLibrary.Tests.IO;

/// <summary>Checks that disposing a document that reads a file releases it safely, even while other threads read.</summary>
public sealed class SourceDisposeTests
{
    /// <summary>The threads reading while the document is disposed.</summary>
    private const int Readers = 6;

    /// <summary>The disposal rounds per seed and source.</summary>
    private const int Rounds = 4;

    /// <summary>The length of the short stream source.</summary>
    private const int ShortLength = 3;

    /// <summary>The object number of the mini document's content stream.</summary>
    private const int ContentStream = 5;

    /// <summary>The kinds that hold a file or mapping.</summary>
    private static readonly string[] FileKinds = ["mapped", "handle", "stream"];

    /// <summary>Disposing while reads are in flight never crashes; each read finishes whole or throws ObjectDisposedException.</summary>
    /// <param name="cancellationToken">Cancels reader startup and the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task DisposeWhileReadingIsSafe(CancellationToken cancellationToken)
    {
        var problems = new ConcurrentQueue<string>();
        var directory = SourceOpener.CreateDirectory();
        try
        {
            foreach (var seed in RobustnessSeeds.Create())
            {
                foreach (var kind in FileKinds)
                {
                    for (var round = 0; round < Rounds; round++)
                    {
                        await DisposeOnceAsync(seed, kind, round, directory, problems, cancellationToken);
                    }
                }
            }
        }
        finally
        {
            SourceOpener.DeleteDirectory(directory);
        }

        await Assert.That(problems).IsEmpty();
    }

    /// <summary>A reader releases its worker between reads and stops on cancellation without disposing the document.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task DisposalReader_YieldsAndStopsOnCancellation(CancellationToken cancellationToken)
    {
        using var document = PdfDocumentReader.Open(RobustnessSeeds.CreateMini(), null);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        using var started = new CountdownEvent(1);
        var allStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var problems = new ConcurrentQueue<string>();
        var job = new ReadJob(document, started, allStarted, problems, "mini", "memory", cancellation.Token);
        var reader = ReadUntilDisposedAsync(job);
        try
        {
            await Assert.That(reader.IsCompleted).IsFalse();
            await allStarted.Task.WaitAsync(cancellationToken);
        }
        finally
        {
            await cancellation.CancelAsync();
            await reader;
        }

        await Assert.That(problems).IsEmpty();
        await Assert.That(document.IsDisposed).IsFalse();
    }

    /// <summary>After disposal, objects and streams held from before throw ObjectDisposedException, and the file is released.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ReadsAfterDisposeThrow()
    {
        var directory = SourceOpener.CreateDirectory();
        try
        {
            foreach (var kind in FileKinds)
            {
                var document = SourceOpener.Open(kind, RobustnessSeeds.CreateMini(), PdfOpenOptions.Default, directory);
                var stream = StoreReading.GetObject(document.Objects, new(ContentStream, 0)).AsStream()!;
                document.Dispose();
                await Assert.That(() => StoreReading.GetObject(document.Objects, new(1, 0))).Throws<ObjectDisposedException>();
                await Assert.That(() => stream.DecodeToArray()).Throws<ObjectDisposedException>();
                await Assert.That(document.Objects.Source.IsDisposed).IsTrue();
            }
        }
        finally
        {
            SourceOpener.DeleteDirectory(directory);
        }
    }

    /// <summary>A mapped window taken before disposal stays readable until it is released.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task MappedWindowOutlivesDisposal()
    {
        var directory = SourceOpener.CreateDirectory();
        try
        {
            var bytes = RobustnessSeeds.CreateMini();
            var path = SourceOpener.WriteFile(bytes, directory);
            var source = MappedPdfByteSource.Open(path);
            var first = ReadFirstAfterDispose(source);
            await Assert.That(first).IsEqualTo(bytes[0]);
            await Assert.That(() => source.Lease(0, 1).Dispose()).Throws<ObjectDisposedException>();
        }
        finally
        {
            SourceOpener.DeleteDirectory(directory);
        }
    }

    /// <summary>A window over a file loaded into pooled memory stays readable until released.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task MemoryWindowOutlivesDisposal()
    {
        var directory = SourceOpener.CreateDirectory();
        try
        {
            var bytes = RobustnessSeeds.CreateMini();
            var path = SourceOpener.WriteFile(bytes, directory);
            var source = MemoryPdfByteSource.ReadFile(path);
            var first = ReadFirstAfterDispose(source);
            await Assert.That(first).IsEqualTo(bytes[0]);
            await Assert.That(() => source.Lease(0, 1).Dispose()).Throws<ObjectDisposedException>();
        }
        finally
        {
            SourceOpener.DeleteDirectory(directory);
        }
    }

    /// <summary>Disposing an empty stream source or reading past the end is harmless.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task StreamSourceReadsPastTheEndAsShort()
    {
        using var source = new StreamPdfByteSource(new MemoryStream(new byte[ShortLength], false));
        var buffer = new byte[ShortLength * ShortLength];
        await Assert.That(source.Read(1, buffer)).IsEqualTo(ShortLength - 1);
        await Assert.That(source.Read(ShortLength, buffer)).IsEqualTo(0);
        await Assert.That(() => source.Lease(ShortLength - 1, ShortLength).Dispose()).Throws<ArgumentOutOfRangeException>();
    }

    /// <summary>Takes a window, disposes the source and reads the window's first byte.</summary>
    /// <param name="source">The source.</param>
    /// <returns>The first byte.</returns>
    private static byte ReadFirstAfterDispose(PdfByteSource source)
    {
        var window = source.Lease(0, 1);
        try
        {
            source.Dispose();
            return window.Span[0];
        }
        finally
        {
            window.Dispose();
        }
    }

    /// <summary>Reads one document from several threads and disposes it while they work.</summary>
    /// <param name="seed">The seed document.</param>
    /// <param name="kind">The source kind.</param>
    /// <param name="round">The round, which sets how long the disposer waits.</param>
    /// <param name="directory">A temporary directory.</param>
    /// <param name="problems">Receives anything unexpected.</param>
    /// <param name="cancellationToken">Cancels reader startup and reading.</param>
    /// <returns>A task.</returns>
    private static async Task DisposeOnceAsync(RobustnessSeeds.Seed seed, string kind, int round, string directory, ConcurrentQueue<string> problems, CancellationToken cancellationToken)
    {
        var document = SourceOpener.Open(kind, seed.Bytes, PdfOpenOptions.Default, directory);
        using var started = new CountdownEvent(Readers);
        var allStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = new Task[Readers];
        var job = new ReadJob(document, started, allStarted, problems, seed.Name, kind, cancellationToken);

        for (var i = 0; i < Readers; i++)
        {
            tasks[i] = ReadUntilDisposedAsync(job);
        }

        try
        {
            await allStarted.Task.WaitAsync(cancellationToken);

            for (var i = 0; i < round; i++)
            {
                await Task.Yield();
            }
        }
        finally
        {
            document.Dispose();
            await Task.WhenAll(tasks);
        }
    }

    /// <summary>Reads until the document is disposed; only ObjectDisposedException may stop the loop.</summary>
    /// <param name="job">The document and what the reader signals and reports to.</param>
    /// <returns>A task that completes when reading stops.</returns>
    private static async Task ReadUntilDisposedAsync(ReadJob job)
    {
        // Yield between reads instead of creating a spinning OS thread for every reader in every round.
        await Task.Yield();
        var (document, started, allStarted, problems, name, kind, cancellationToken) = job;
        if (started.Signal())
        {
            allStarted.SetResult();
        }

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                _ = DocumentExerciser.Read(document);
                await Task.Yield();
            }
        }
        catch (ObjectDisposedException)
        {
            // A read after (or racing with) the dispose; this is the expected way out.
        }
        catch (Exception ex)
        {
            problems.Enqueue(string.Create(CultureInfo.InvariantCulture, $"{name} via {kind}: {ex}"));
        }
    }

    /// <summary>What one reading thread reads and reports to.</summary>
    /// <param name="Document">The document.</param>
    /// <param name="Started">Signalled when the reader starts.</param>
    /// <param name="AllStarted">Completes when every reader has started.</param>
    /// <param name="Problems">Receives anything unexpected.</param>
    /// <param name="Name">The seed name.</param>
    /// <param name="Kind">The source kind.</param>
    /// <param name="CancellationToken">Cancels the read loop.</param>
    private sealed record ReadJob(
        PdfDocument Document,
        CountdownEvent Started,
        TaskCompletionSource AllStarted,
        ConcurrentQueue<string> Problems,
        string Name,
        string Kind,
        CancellationToken CancellationToken);
}
