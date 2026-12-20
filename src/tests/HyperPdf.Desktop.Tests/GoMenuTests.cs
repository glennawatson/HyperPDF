// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Desktop.Views;
using HyperPdf.Localisation;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels.Viewing;
using HyperPresentation.Controls.Elements;
using Microsoft.Extensions.Logging.Abstractions;

namespace HyperPdf.Desktop.Tests;

/// <summary>Chooses items of the Go menu with several documents open and checks they act on the document shown.</summary>
public sealed class GoMenuTests
{
    /// <summary>The pages of the second document.</summary>
    private const int SecondPages = 4;

    /// <summary>The longest wait for a document or a page change.</summary>
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);

    /// <summary>The time between checks while waiting.</summary>
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(10);

    /// <summary>Verifies that Next Page and Last Page move the document that is shown, not the one that was opened first.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task NextAndLastPage_WithTwoDocumentsOpen_MoveTheSelectedOne(CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithMainAsync(
            static async (main, token) =>
            {
                var other = Directory.CreateTempSubdirectory("hyperpdf-go-menu").FullName;
                try
                {
                    var first = main.SelectedTab!;
                    var path = Path.Combine(other, "second.pdf");
                    await File.WriteAllBytesAsync(path, TestPdf.Create(SecondPages), token);
                    main.Open([path]);
                    await WaitAsync(() => main.SelectedTab is { IsLoaded: true, LayoutVersion: > 0 } tab && tab != first, token);
                    var second = main.SelectedTab!;
                    var window = new MainView();
                    using var bindings = window.Bind(main, NullLogger.Instance);

                    Choose(window, "_Next Page");
                    await WaitAsync(() => second.CurrentPageIndex == 1, token);
                    var afterNext = second.CurrentPageIndex;
                    Choose(window, "_Last Page");
                    await WaitAsync(() => second.CurrentPageIndex == SecondPages - 1, token);

                    await Assert.That(afterNext).IsEqualTo(1);
                    await Assert.That(second.CurrentPageIndex).IsEqualTo(SecondPages - 1);
                    await Assert.That(first.CurrentPageIndex).IsEqualTo(0);
                }
                finally
                {
                    Directory.Delete(other, true);
                }
            },
            cancellationToken);

    /// <summary>Chooses a menu item by its text in the string table.</summary>
    /// <param name="window">The bound window.</param>
    /// <param name="text">The item's text, as the layout writes it.</param>
    private static void Choose(MainView window, string text)
    {
        var shown = ResourceCatalog.UiText.Get(text);
        Elements(window.Content).OfType<MenuItem>().First(item => item.Text == shown).Click();
    }

    /// <summary>Lists every element under a panel, depth first.</summary>
    /// <param name="root">The panel.</param>
    /// <returns>The elements.</returns>
    private static IEnumerable<IElement> Elements(IElement root)
    {
        if (root is not IPanel panel)
        {
            yield break;
        }

        foreach (var child in panel.Children)
        {
            yield return child;
            foreach (var nested in Elements(child))
            {
                yield return nested;
            }
        }
    }

    /// <summary>Waits until something is so.</summary>
    /// <param name="done">Whether it is so.</param>
    /// <param name="cancellationToken">Ends the wait early.</param>
    /// <returns>A task that completes when it is so, or when the limit passes and the caller's assertion reports it.</returns>
    private static async Task WaitAsync(Func<bool> done, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(WaitLimit);
        using var timer = new PeriodicTimer(PollInterval);
        try
        {
            while (!done())
            {
                _ = await timer.WaitForNextTickAsync(limit.Token);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // The condition never held; the caller's assertion reports it.
        }
    }
}
