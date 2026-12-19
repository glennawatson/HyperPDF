// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.TestAssets;
using HyperPdf.ViewModels;

namespace HyperPdf.Desktop.Tests;

/// <summary>Runs a check against a window with two documents open, the second one shown.</summary>
internal static class TwoTabs
{
    /// <summary>The pages of the second document.</summary>
    private const int SecondPages = 2;

    /// <summary>The longest wait for the second document.</summary>
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    /// <summary>The time between checks while waiting.</summary>
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(10);

    /// <summary>Opens the documents and runs a check.</summary>
    /// <param name="check">The check, which is given the window's view model.</param>
    /// <param name="cancellationToken">Ends the wait early.</param>
    /// <returns>A task that completes when the check is done.</returns>
    internal static Task WithAsync(Func<MainViewModel, CancellationToken, Task> check, CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithMainAsync(
            async (main, token) =>
            {
                var folder = Directory.CreateTempSubdirectory("hyperpdf-second").FullName;
                try
                {
                    var first = main.SelectedTab!;
                    var path = Path.Combine(folder, "second.pdf");
                    await File.WriteAllBytesAsync(path, TestPdf.Create(SecondPages), token);
                    main.Open([path]);
                    await WaitAsync(() => main.SelectedTab is { IsLoaded: true, LayoutVersion: > 0 } tab && tab != first, token);
                    await check(main, token);
                }
                finally
                {
                    Directory.Delete(folder, true);
                }
            },
            cancellationToken);

    /// <summary>Waits until something is so.</summary>
    /// <param name="done">Whether it is so.</param>
    /// <param name="cancellationToken">Ends the wait early.</param>
    /// <returns>A task that completes when it is so.</returns>
    internal static async Task WaitAsync(Func<bool> done, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(Limit);
        using var timer = new PeriodicTimer(PollInterval);
        while (!done())
        {
            _ = await timer.WaitForNextTickAsync(limit.Token);
        }
    }
}
