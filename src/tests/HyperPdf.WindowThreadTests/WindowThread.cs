// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.WindowThreadTests;

/// <summary>
/// Stands in for a window's thread: what is posted to it runs one piece at a time, in order. Each test has its own, which work the test
/// starts elsewhere finds again through <see cref="OfTheTest"/>, so tests still run side by side.
/// </summary>
internal sealed class WindowThread : SynchronizationContext
{
    /// <summary>The window thread of the test that is running, carried into the work it starts.</summary>
    private static readonly AsyncLocal<WindowThread?> Running = new();

    /// <summary>The work waiting, and the lock on <see cref="_busy"/>.</summary>
    private readonly Queue<WindowWork> _waiting = new();

    /// <summary>Whether a thread is running the work.</summary>
    private bool _busy;

    /// <summary>Gets the window thread of the test that is running, or <see langword="null"/> outside one.</summary>
    internal static WindowThread? OfTheTest => Running.Value;

    /// <inheritdoc/>
    public override void Post(SendOrPostCallback d, object? state)
    {
        ArgumentNullException.ThrowIfNull(d);
        lock (_waiting)
        {
            _waiting.Enqueue(new(d, state, ExecutionContext.Capture()));
            if (_busy)
            {
                return;
            }

            _busy = true;
        }

        _ = ThreadPool.UnsafeQueueUserWorkItem(static window => window.RunWaiting(), this, false);
    }

    /// <inheritdoc/>
    public override SynchronizationContext CreateCopy() => this;

    /// <summary>Waits until everything posted so far has run, as the moment between two presses does for a person.</summary>
    /// <returns>A task that completes when it has.</returns>
    /// <exception cref="InvalidOperationException">No test is running on a window thread.</exception>
    internal static Task SettleAsync()
    {
        var settled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        (OfTheTest ?? throw new InvalidOperationException("The test does not run on a window thread.")).Post(static done => ((TaskCompletionSource)done!).SetResult(), settled);
        return settled.Task;
    }

    /// <summary>Runs a test on this thread.</summary>
    /// <param name="test">The test.</param>
    /// <returns>A task that ends as the test does.</returns>
    internal Task RunAsync(Func<ValueTask> test)
    {
        var ended = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Running.Value = this;
        Post(_ => _ = StartAsync(test, ended), null);
        return ended.Task;
    }

    /// <summary>Starts a test and passes on how it ends.</summary>
    /// <param name="test">The test.</param>
    /// <param name="ended">Told how the test ends.</param>
    /// <returns>A task that completes once it has been told.</returns>
    private static async Task StartAsync(Func<ValueTask> test, TaskCompletionSource ended)
    {
        try
        {
            await test();
            ended.SetResult();
        }
        catch (Exception failure)
        {
            ended.SetException(failure);
        }
    }

    /// <summary>Runs the waiting work until there is none.</summary>
    private void RunWaiting()
    {
        var before = SynchronizationContext.Current;
        SetSynchronizationContext(this);
        try
        {
            while (Next() is { } work)
            {
                if (work.Context is { } context)
                {
                    ExecutionContext.Run(context, static state => ((WindowWork)state!).Run(), work);
                }
                else
                {
                    work.Run();
                }
            }
        }
        finally
        {
            SetSynchronizationContext(before);
        }
    }

    /// <summary>Takes the next piece of work, or says the thread is free.</summary>
    /// <returns>The work, or <see langword="null"/> when none waits.</returns>
    private WindowWork? Next()
    {
        lock (_waiting)
        {
            if (_waiting.TryDequeue(out var work))
            {
                return work;
            }

            _busy = false;
            return null;
        }
    }

    /// <summary>One piece of work.</summary>
    /// <param name="Callback">What to run.</param>
    /// <param name="State">What it is given.</param>
    /// <param name="Context">What flows into it.</param>
    private sealed record WindowWork(SendOrPostCallback Callback, object? State, ExecutionContext? Context)
    {
        /// <summary>Runs it.</summary>
        internal void Run() => Callback(State);
    }
}
