// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Desktop.Views;
using HyperPdf.TestAssets;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Rendering.Cpu;
using HyperPresentation.Windowing.Windows;
using Microsoft.Extensions.Logging.Abstractions;

namespace HyperPdf.Desktop.Tests;

/// <summary>Rests the pointer on a bound window's tab headers and checks the preview.</summary>
public sealed class TabPreviewTests
{
    /// <summary>The pages of the second document.</summary>
    private const int SecondPages = 2;

    /// <summary>The pointer's step along and down the window while looking for a header.</summary>
    private const int Step = 8;

    /// <summary>The longest wait for the preview's picture.</summary>
    private static readonly TimeSpan PictureLimit = TimeSpan.FromSeconds(30);

    /// <summary>The time between checks while waiting.</summary>
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(10);

    /// <summary>Verifies that resting on another tab's header shows its page and caption, and leaving closes the preview.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task RestingOnAnotherTab_ShowsItsPreview_AndLeavingClosesIt(CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithMainAsync(
            static async (main, token) =>
            {
                var other = Directory.CreateTempSubdirectory("hyperpdf-preview").FullName;
                try
                {
                    var first = main.SelectedTab!;
                    var path = Path.Combine(other, "second.pdf");
                    await File.WriteAllBytesAsync(path, TestPdf.Create(SecondPages), token);
                    main.Open([path]);
                    await WaitAsync(() => main.SelectedTab is { IsLoaded: true, LayoutVersion: > 0 } tab && tab != first, token);

                    using var backend = new CpuRenderBackend(static (_, _, _) => { });
                    backend.Resize(new(ViewPictures.Width, ViewPictures.Height));
                    var view = new MainView();
                    using var bindings = view.Bind(main, NullLogger.Instance);
                    ElementHost? window = null;
                    var shown = false;
                    await ViewPictures.DrawAsync(
                        backend,
                        view.Content,
                        "tab-preview.png",
                        async host =>
                        {
                            window = host;
                            shown = RestOnTab(host, view.Tabs, 0);
                            await WaitAsync(() => first.PreviewImage is not null, token);
                        },
                        token);

                    await Assert.That(shown).IsTrue();
                    await Assert.That(window!.HoverCard).IsNotNull();
                    await Assert.That(first.PreviewCaption).IsNotEmpty();
                    Move(window, 0, ViewPictures.Height - 1);

                    await Assert.That(window.HoverCard).IsNull();
                    await Assert.That(first.PreviewImage).IsNull();
                }
                finally
                {
                    Directory.Delete(other, true);
                }
            },
            cancellationToken);

    /// <summary>Verifies that the preview of a document that has not been read yet gives its name and leaves no room for a picture.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task UnreadDocument_IsPreviewedByItsName(CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithTabAsync(
            static async (tab, _) =>
            {
                tab.PreparePreview();
                var view = new TabPreviewView();
                using var bindings = view.Bind(tab, NullLogger.Instance);
                var pictured = view.PictureRow.IsVisible;
                tab.EndPreview();

                await Assert.That(pictured).IsTrue();
                await Assert.That(view.PictureRow.IsVisible).IsFalse();
                await Assert.That(view.Place.IsVisible).IsFalse();
                await Assert.That(view.DocumentName.Text).IsNotEmpty();
            },
            cancellationToken);

    /// <summary>Moves the pointer over the window until it rests on a tab's header.</summary>
    /// <param name="host">The window.</param>
    /// <param name="tabs">The tabs.</param>
    /// <param name="index">The tab wanted.</param>
    /// <returns><see langword="true"/> when the header was found.</returns>
    private static bool RestOnTab(ElementHost host, TabView tabs, int index)
    {
        for (var y = 0; y < ViewPictures.Height; y += Step)
        {
            for (var x = 0; x < ViewPictures.Width; x += Step)
            {
                Move(host, x, y);
                if (tabs.HoveredTab.Page is not null && tabs.HoveredTab.Index == index)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Moves the pointer.</summary>
    /// <param name="host">The window.</param>
    /// <param name="x">Across.</param>
    /// <param name="y">Down.</param>
    private static void Move(ElementHost host, int x, int y) => _ = ElementInput.Handle(host, new(WindowEventKind.PointerMoved, x, y, 0, 0));

    /// <summary>Waits until something is so.</summary>
    /// <param name="done">Whether it is so.</param>
    /// <param name="cancellationToken">Ends the wait early.</param>
    /// <returns>A task that completes when it is so.</returns>
    private static async Task WaitAsync(Func<bool> done, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(PictureLimit);
        using var timer = new PeriodicTimer(PollInterval);
        while (!done())
        {
            _ = await timer.WaitForNextTickAsync(limit.Token);
        }
    }
}
