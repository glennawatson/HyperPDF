// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Ocr;
using HyperPdf.ViewModels.Preferences;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks the window that ticks, downloads and removes the languages text can be recognised in.</summary>
public sealed class OcrLanguagesViewModelTests
{
    /// <summary>Ticking a language saves the choice at once in the window of languages, and its button downloads it.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task TickedLanguage_IsSaved_AndDownloads(CancellationToken cancellationToken)
    {
        using var test = new TestServices(new FakeOcr(true));
        using var languages = new OcrLanguagesViewModel(test.Services);
        var other = languages.Items.First(static item => item.CanDownload);

        var downloaded = other.WhenChanged(static item => item.IsDownloaded).Where(static ready => ready).Take(1).ToTask(cancellationToken);
        other.IsSelected = true;
        _ = await other.DownloadCommand.Execute().ToTask(cancellationToken);

        await Assert.That(other.IsSelected).IsTrue();
        await Assert.That(test.Services.Settings.OcrLanguage).Contains(other.Pack.Code);
        await Assert.That(await downloaded).IsTrue();
    }

    /// <summary>Removing the languages that are not ticked deletes their packs and keeps the ticked ones.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task UntickedDownloadedLanguagesAreRemoved(CancellationToken cancellationToken)
    {
        using var test = new TestServices(new FakeOcr(true));
        var kept = OcrLanguageCatalog.Find("deu")!;
        var dropped = OcrLanguageCatalog.Find("fra")!;
        _ = await test.Services.Ocr.Download([kept, dropped], new Progress<double>()).ToTask(cancellationToken);
        test.Services.Settings.OcrLanguage = kept.Code;
        using var languages = new OcrLanguagesViewModel(test.Services);
        var keptRow = languages.Items.Single(item => item.Pack == kept);
        var droppedRow = languages.Items.Single(item => item.Pack == dropped);

        await Assert.That(droppedRow.IsDownloaded).IsTrue();
        await Assert.That(keptRow.IsDownloaded).IsTrue();

        _ = await languages.RemoveUntickedCommand.Execute().ToTask(cancellationToken);

        await Assert.That(droppedRow.IsDownloaded).IsFalse();
        await Assert.That(keptRow.IsDownloaded).IsTrue();
        await Assert.That(test.Services.Ocr.IsDownloaded(dropped)).IsFalse();
        await Assert.That(test.Services.Ocr.IsDownloaded(kept)).IsTrue();
    }
}
