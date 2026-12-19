// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI;
using ReactiveUI.Primitives.Concurrency;
using TUnit.Core.Interfaces;

namespace HyperPdf.WindowThreadTests;

/// <summary>
/// Runs each test on a window thread of its own, and has view models deliver to the thread of the test they belong to. Elements and
/// commands are made for one thread, so a test that let them be changed from several at once would fail now and then.
/// </summary>
public sealed class WindowThreadExecutor : ITestExecutor
{
    /// <summary>Has view models deliver to the running test's window thread.</summary>
    [Before(Assembly)]
    public static void DeliverToTheRunningTest() => RxSchedulers.MainThreadScheduler = new SynchronizationContextSequencer(new RunningTest());

    /// <inheritdoc/>
    public async ValueTask ExecuteTest(TestContext context, Func<ValueTask> action) => await new WindowThread().RunAsync(action);

    /// <summary>Passes work on to the window thread of the test it came from, or to any thread when it came from none.</summary>
    private sealed class RunningTest : SynchronizationContext
    {
        /// <inheritdoc/>
        public override void Post(SendOrPostCallback d, object? state)
        {
            if (WindowThread.OfTheTest is { } window)
            {
                window.Post(d, state);
                return;
            }

            base.Post(d, state);
        }

        /// <inheritdoc/>
        public override SynchronizationContext CreateCopy() => this;
    }
}
