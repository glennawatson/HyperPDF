// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Rendering;
using HyperPdf.Core.Settings;
using HyperPdf.Desktop.Views;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels.Preferences;
using HyperPresentation.Rendering.Cpu;
using Microsoft.Extensions.Logging.Abstractions;

namespace HyperPdf.Desktop.Tests;

/// <summary>Draws each tab of Preferences over a document, with choices made, so their samples can be seen.</summary>
public sealed class PreferencesPicturesTests
{
    /// <summary>The colour of the paper tried.</summary>
    private const uint Paper = 0xFF1D2B3A;

    /// <summary>The colour of the ink tried.</summary>
    private const uint Ink = 0xFFF5E6C8;

    /// <summary>The longest wait for the samples to be drawn.</summary>
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    /// <summary>Verifies that a tab fits the window with its buttons in view, names every control, and draws it.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="name">The tab's name.</param>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(0, "general")]
    [Arguments(1, "appearance")]
    [Arguments(2, "documents")]
    [Arguments(3, "speech")]
    [Arguments(4, "languages")]
    [Arguments(5, "display")]
    public Task Tab_IsDrawnWithItsSamples(int tab, string name, CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithMainAsync(
            GuideDocument.Create(),
            async (main, token) =>
            {
                using var backend = new CpuRenderBackend(static (_, _, _) => { });
                backend.Resize(new(ViewPictures.Width, ViewPictures.Height));
                var window = new MainView();
                using var windowBindings = window.Bind(main, NullLogger.Instance);
                using var preferences = new PreferencesViewModel(main.SelectedTab!.Services);
                var view = new PreferencesView();
                using var bindings = view.Bind(preferences, NullLogger.Instance);
                List<string> unnamed = [];
                await ViewPictures.DrawAsync(
                    backend,
                    window.Content,
                    $"preferences-{name}.png",
                    async host =>
                    {
                        host.ShowDialog(view.Content);
                        preferences.PageTone = (int)PageToneChoice.Custom;
                        preferences.CustomPaper = Paper;
                        preferences.CustomInk = Ink;
                        preferences.Sharpness.TextEdges = (int)TextEdgeChoice.Sharp;
                        view.Sections.SelectedIndex = tab;
                        var preview = preferences.Preview;
                        await Assert.That(() => preview.Text.Chosen.Pixels.Equals(preview.Text.Now.Pixels)).WaitsFor(static same => same.IsFalse(), Limit, cancellationToken: token);
                        unnamed = SpokenNames.Missing(host);
                        await ViewPictures.SettleAsync(backend, host, main.SelectedTab.Services.SheetRenderer, token);
                        await TwoTabs.WaitAsync(() => main.SelectedTab.PageTiles.All(static tile => tile.Image is not null), token);
                    },
                    token);

                await Assert.That(unnamed).IsEmpty();
                await Assert.That(view.Apply.Bounds.Bottom).IsLessThan(ViewPictures.Height);
                await Assert.That(view.Apply.Bounds.Right).IsLessThan(ViewPictures.Width);
            },
            cancellationToken);
}
