// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Settings;
using HyperPdf.ViewModels.Reading;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Tests Focus Mode's text size, the settings it keeps, and going from page to page.</summary>
public sealed class FocusModeViewModelTests
{
    /// <summary>The pages of the document.</summary>
    private const int Pages = 3;

    /// <summary>More steps than there are sizes.</summary>
    private const int ManySteps = 40;

    /// <summary>The text grows and shrinks a step at a time, and stops at the largest and smallest sizes.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task TextSizeStopsAtItsLimits(CancellationToken token)
    {
        const double Smallest = 12;
        const double Largest = 32;
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        var focus = await OpenAsync(test, main);
        var start = focus.FontSize;

        _ = await focus.LargerCommand.Execute().ToTask(token);
        var larger = focus.FontSize;
        for (var i = 0; i < ManySteps; i++)
        {
            _ = await focus.LargerCommand.Execute().ToTask(token);
        }

        var largest = focus.FontSize;
        for (var i = 0; i < ManySteps; i++)
        {
            _ = await focus.SmallerCommand.Execute().ToTask(token);
        }

        await Assert.That(larger).IsEqualTo(start + 1);
        await Assert.That(largest).IsEqualTo(Largest);
        await Assert.That(focus.FontSize).IsEqualTo(Smallest);
        await Assert.That(test.Services.Settings.FocusFontSize).IsEqualTo(Smallest);
    }

    /// <summary>Each choice in the text settings is kept for the next start.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task ChoicesAreKept(CancellationToken token)
    {
        const double Spacing = 2;
        const double Width = 60;
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        var focus = await OpenAsync(test, main);
        var band = !focus.FocusBand;
        _ = focus.ShowSettingsInteraction.RegisterHandler(context =>
        {
            context.Input.LineSpacing = Spacing;
            context.Input.ParagraphSpacing = Spacing;
            context.Input.TextWidth = Width;
            context.Input.FocusBand = band;
            context.Input.WordHighlight = false;
            context.SetOutput(RxVoid.Default);
        });

        _ = await focus.ShowSettingsCommand.Execute().ToTask(token);
        var kept = new SettingsStore(Path.Combine(test.Directory, "settings.json")).Load();

        await Assert.That(kept.FocusLineSpacing).IsEqualTo(Spacing);
        await Assert.That(kept.FocusParagraphSpacing).IsEqualTo(Spacing);
        await Assert.That(kept.FocusTextWidth).IsEqualTo((int)Width);
        await Assert.That(kept.FocusBand).IsEqualTo(band);
        await Assert.That(kept.ReadAloudHighlight).IsEqualTo(ReadAloudHighlight.Sentence);
    }

    /// <summary>The page buttons go to the next page's text and back, and stop at the ends.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task GoesFromPageToPage(CancellationToken token)
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        var focus = await OpenAsync(test, main);

        _ = await focus.PreviousTextPageCommand.Execute().ToTask(token);
        var first = focus.ColumnPage;
        _ = await focus.NextTextPageCommand.Execute().ToTask(token);
        _ = await TestWait.UntilAsync(() => focus.ColumnPage == 1, () => $"Page {focus.ColumnPage}");
        _ = await focus.PreviousTextPageCommand.Execute().ToTask(token);
        _ = await TestWait.UntilAsync(() => focus.ColumnPage == 0, () => $"Page {focus.ColumnPage}");

        await Assert.That(first).IsEqualTo(0);
        await Assert.That(focus.Dimming).IsEqualTo(0);
    }

    /// <summary>Opens a document in Focus Mode and waits for its text.</summary>
    /// <param name="test">The services.</param>
    /// <param name="main">The window.</param>
    /// <returns>Focus Mode.</returns>
    private static async Task<FocusModeViewModel> OpenAsync(TestServices test, MainViewModel main)
    {
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("focus.pdf", Pages)]);
        var focus = main.SelectedTab!.FocusMode;
        focus.IsOn = true;
        _ = await TestWait.UntilAsync(() => focus.Column.Count >= Pages, () => $"{focus.Column.Count} blocks");
        return focus;
    }
}
