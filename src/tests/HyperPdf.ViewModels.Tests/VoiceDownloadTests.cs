// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Windows.Input;
using HyperPdf.Core.Settings;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels.Preferences;
using HyperPdf.ViewModels.Reading;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks that a voice that is not on this computer is offered as soon as it is chosen, and can be downloaded and deleted.</summary>
public sealed class VoiceDownloadTests
{
    /// <summary>Verifies that choosing a voice that is not here offers it at once and stops Play, and that a voice that is here puts Play back.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ChosenVoice_IsOfferedAtOnce_AndPlayWaitsForIt()
    {
        using var open = await OpenWithVoiceAsync();
        var reader = open.Tab.ReadAloud;
        reader.IsOpen = true;
        reader.Pause();
        var play = (ICommand)reader.PlayPauseCommand;
        var before = play.CanExecute(null);

        reader.VoiceIndex = PlaceOf(SpeechEngineChoice.Kokoro);
        var offered = reader.CanDownloadVoice;
        var waiting = play.CanExecute(null);
        var page = ((ICommand)reader.ReadThisPageCommand).CanExecute(null);
        var rest = ((ICommand)reader.ReadToEndCommand).CanExecute(null);
        reader.VoiceIndex = PlaceOf(SpeechEngineChoice.OnDevice);

        await Assert.That(before).IsTrue();
        await Assert.That(offered).IsTrue();
        await Assert.That(waiting).IsFalse();
        await Assert.That(page).IsFalse();
        await Assert.That(rest).IsFalse();
        await Assert.That(reader.CanDownloadVoice).IsFalse();
        await Assert.That(play.CanExecute(null)).IsTrue();
        await Assert.That(reader.IsPlaying).IsFalse();
    }

    /// <summary>Verifies that a voice downloaded in Preferences is ready in the Read Aloud bar, and one deleted there is offered again.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Preferences_DownloadAndDeleteVoices_AndTheBarFollows(CancellationToken cancellationToken)
    {
        using var open = await OpenWithVoiceAsync();
        var services = open.Tab.Services;
        var reader = open.Tab.ReadAloud;
        reader.IsOpen = true;
        reader.Pause();
        reader.VoiceIndex = PlaceOf(SpeechEngineChoice.Kokoro);
        using var preferences = new PreferencesViewModel(services);
        var kokoro = preferences.Voices.Items.Single(static item => item.Choice.SpeechEngine == SpeechEngineChoice.Kokoro);
        var missing = kokoro.IsDownloaded;

        _ = await kokoro.DownloadCommand.Execute().ToTask(cancellationToken);
        _ = await TestWait.UntilAsync(() => kokoro.IsDownloaded && !preferences.Voices.Downloads.IsDownloading);
        var ready = !reader.CanDownloadVoice;
        var said = preferences.Voices.Downloads.StatusText;
        _ = await kokoro.RemoveCommand.Execute().ToTask(cancellationToken);

        await Assert.That(missing).IsFalse();
        await Assert.That(ready).IsTrue();
        await Assert.That(said).Contains("Kokoro");
        await Assert.That(kokoro.IsDownloaded).IsFalse();
        await Assert.That(kokoro.CanDownload).IsTrue();
        await Assert.That(kokoro.CanRemove).IsFalse();
        await Assert.That(services.Speech.MissingBytesFor(kokoro.Choice)).IsEqualTo(FakeVoiceFile.Bytes);
        await Assert.That(reader.CanDownloadVoice).IsTrue();
    }

    /// <summary>Finds the first voice of an engine in the list offered.</summary>
    /// <param name="engine">The engine.</param>
    /// <returns>The voice's place.</returns>
    private static int PlaceOf(SpeechEngineChoice engine) => Array.FindIndex(ReadAloudViewModel.Offered, choice => choice.Engine == engine);

    /// <summary>Opens a document on a computer that has the first voice and not the second.</summary>
    /// <returns>The open document.</returns>
    private static async Task<OpenPages> OpenWithVoiceAsync()
    {
        var test = new TestServices(new FallbackPlatform(), new FakeSpeech(true, true) { KeepsFiles = true });
        _ = await test.Services.Speech.DownloadVoice(new(), new Progress<double>()).ToTask();
        return await OpenPages.OpenAsync(TestPdf.Create(1), test);
    }
}
