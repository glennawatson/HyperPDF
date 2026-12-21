// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Settings;
using HyperPdf.Core.Updates;
using HyperPdf.Engine;
using HyperPdf.ViewModels.Updates;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks what the viewer says and does about new versions: quietly offered, skipped on request, and installed by the copy's own route.</summary>
public sealed class UpdatesViewModelTests : IDisposable
{
    /// <summary>The newer release in these tests.</summary>
    private const string NewerTag = "1.3.0";

    /// <summary>The working folder.</summary>
    private readonly TestServices _test = new();

    /// <summary>The fake releases.</summary>
    private readonly FakeReleases _releases = new() { Offer = FakeReleases.Release(NewerTag) };

    /// <summary>The services of the view model under test, made by <see cref="Make"/>.</summary>
    private AppServices? _services;

    /// <inheritdoc/>
    public void Dispose()
    {
        _services?.Dispose();
        _test.Dispose();
    }

    /// <summary>Verifies that a newer release found shows the tool bar button and names the version.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task LookNow_ShowsANewerRelease()
    {
        using var updates = Make(UpdateRoute.ReplaceInPlace);

        _ = await updates.LookNow().ToTask();

        await Assert.That(updates.Stage).IsEqualTo(UpdateStage.Available);
        await Assert.That(updates.IsOffered).IsTrue();
        await Assert.That(updates.CanInstall).IsTrue();
        await Assert.That(updates.HeadingText).IsEqualTo("Version 1.3.0 is out.");
        await Assert.That(updates.IndicatorText).IsEqualTo("Update available");
        await Assert.That(updates.CurrentVersionText).IsEqualTo("You have version 1.2.0.");
    }

    /// <summary>Verifies that a look that finds nothing newer says so and shows no button.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task LookNow_SaysWhenTheVersionIsTheNewest()
    {
        _releases.Offer = null;
        using var updates = Make(UpdateRoute.ReplaceInPlace);

        _ = await updates.LookNow().ToTask();

        await Assert.That(updates.Stage).IsEqualTo(UpdateStage.Newest);
        await Assert.That(updates.IsOffered).IsFalse();
        await Assert.That(updates.StatusText).IsEqualTo("You have the newest version.");
    }

    /// <summary>Verifies that a look the reader asked for says why it failed.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task LookNow_SaysWhyItFailed()
    {
        _releases.LookFailure = new HttpRequestException("No connection.");
        using var updates = Make(UpdateRoute.ReplaceInPlace);

        _ = await updates.LookNow().ToTask();

        await Assert.That(updates.Stage).IsEqualTo(UpdateStage.Failed);
        await Assert.That(updates.StatusText).IsEqualTo("Could not look for a new version: No connection.");
    }

    /// <summary>Verifies that a skipped release leaves the tool bar, is remembered, and that a later release is offered again.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Skip_HidesTheReleaseUntilALaterOne()
    {
        using var updates = Make(UpdateRoute.ReplaceInPlace);
        _ = await updates.LookNow().ToTask();

        _ = await updates.SkipCommand.Execute().ToTask();
        var hidden = updates.IsOffered;
        var saved = new SettingsStore(_services!.SettingsStore.FilePath).Load().SkippedUpdateVersion;
        _releases.Offer = FakeReleases.Release("1.4.0");
        _ = await updates.LookNow().ToTask();

        await Assert.That(hidden).IsFalse();
        await Assert.That(saved).IsEqualTo(NewerTag);
        await Assert.That(updates.IsOffered).IsTrue();
    }

    /// <summary>Verifies that an installer is downloaded into the update folder and handed to the system.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Install_HandsTheInstallerToTheSystem()
    {
        using var updates = Make(UpdateRoute.SystemInstaller);
        var opened = new List<string>();
        using var installer = updates.OpenInstallerInteraction.RegisterHandler(context =>
        {
            opened.Add(context.Input);
            context.SetOutput(true);
        });
        _ = await updates.LookNow().ToTask();

        _ = await updates.InstallCommand.Execute().ToTask();

        await Assert.That(opened).IsEquivalentTo([Path.Combine(_services!.Updates.DownloadFolder, "HyperPDF-1.3.0-x86_64.AppImage")]);
        await Assert.That(updates.Stage).IsEqualTo(UpdateStage.InstallerOpened);
        await Assert.That(updates.StatusText).IsEqualTo("The installer is open. Follow its steps to finish the update.");
        await Assert.That(_releases.Replaced).IsEmpty();
    }

    /// <summary>Verifies that a copy replaced in place takes the download, offers a restart and restarts on the replaced program.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Install_PutsTheNewVersionInPlace()
    {
        using var updates = Make(UpdateRoute.ReplaceInPlace);
        var restarted = new List<string>();
        using var restart = updates.RestartInteraction.RegisterHandler(context =>
        {
            restarted.Add(context.Input);
            context.SetOutput(RxVoid.Default);
        });
        _ = await updates.LookNow().ToTask();

        _ = await updates.InstallCommand.Execute().ToTask();
        _ = await updates.RestartCommand.Execute().ToTask();

        await Assert.That(_releases.Replaced.Count).IsEqualTo(1);
        await Assert.That(updates.Stage).IsEqualTo(UpdateStage.Replaced);
        await Assert.That(updates.CanRestart).IsTrue();
        await Assert.That(updates.IndicatorText).IsEqualTo("Restart to update");
        await Assert.That(updates.BannerText).IsEqualTo("Version 1.3.0 is in place. Restart the viewer to use it.");
        await Assert.That(restarted).IsEquivalentTo([FakeReleases.ReplacedPath]);
    }

    /// <summary>Verifies that a download that did not arrive whole says why and can be tried again.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Install_SaysWhyTheDownloadFailed()
    {
        _releases.DownloadFailure = new InvalidDataException("HyperPDF-1.3.0-x86_64.AppImage did not download intact; try again.");
        using var updates = Make(UpdateRoute.ReplaceInPlace);
        _ = await updates.LookNow().ToTask();

        _ = await updates.InstallCommand.Execute().ToTask();

        await Assert.That(updates.Stage).IsEqualTo(UpdateStage.Failed);
        await Assert.That(updates.StatusText).IsEqualTo("HyperPDF-1.3.0-x86_64.AppImage did not download intact; try again.");
        await Assert.That(updates.CanInstall).IsTrue();
        await Assert.That(_releases.Replaced).IsEmpty();
    }

    /// <summary>Verifies that a copy updated from the release page cannot install by itself, and opens the release's page.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task DownloadPageRoute_OpensTheReleasePage()
    {
        using var updates = Make(UpdateRoute.DownloadPage);
        var pages = new List<Uri>();
        using var browser = updates.OpenReleasePageInteraction.RegisterHandler(context =>
        {
            pages.Add(context.Input);
            context.SetOutput(true);
        });
        _ = await updates.LookNow().ToTask();

        _ = await updates.OpenReleasePageCommand.Execute().ToTask();

        await Assert.That(updates.IsOffered).IsTrue();
        await Assert.That(updates.CanInstall).IsFalse();
        await Assert.That(pages.Select(static page => page.AbsoluteUri)).IsEquivalentTo(["https://github.com/glennawatson/HyperPDF/releases/tag/1.3.0"]);
    }

    /// <summary>Verifies that the viewer asks GitHub by itself at most once a day, and again once the day has passed.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task LookWhenDue_AsksGitHubOnceADay()
    {
        using var updates = Make(UpdateRoute.ReplaceInPlace);

        _ = await updates.LookWhenDue().ToTask();
        var first = _releases.Looks;
        _releases.Clock.Now += UpdateLooks.Period - TimeSpan.FromMinutes(1);
        _ = await updates.LookWhenDue().ToTask();
        var sameDay = _releases.Looks;
        _releases.Clock.Now += TimeSpan.FromMinutes(1);
        _ = await updates.LookWhenDue().ToTask();

        await Assert.That(first).IsEqualTo(1);
        await Assert.That(sameDay).IsEqualTo(first);
        await Assert.That(_releases.Looks).IsEqualTo(first + 1);
        await Assert.That(updates.IsOffered).IsTrue();
    }

    /// <summary>Verifies that a window opened after another window looked offers the release from the kept list, without asking GitHub.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task LookWhenDue_ReadsTheKeptListWhenAnotherWindowLooked()
    {
        _releases.Kept = FakeReleases.Release(NewerTag);
        _releases.Offer = null;
        using var updates = Make(UpdateRoute.ReplaceInPlace);
        UpdateLooks.Record(_services!.Updates.LookRecord, _releases.Clock.Now);

        _ = await updates.LookWhenDue().ToTask();

        await Assert.That(_releases.Looks).IsEqualTo(0);
        await Assert.That(updates.IsOffered).IsTrue();
        await Assert.That(updates.Offer!.Tag).IsEqualTo(NewerTag);
    }

    /// <summary>Verifies that a look that failed by itself says nothing, and that GitHub is asked once more an hour later and no more that day.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task LookWhenDue_LooksOnceMoreAfterAFailure()
    {
        _releases.LookFailure = new HttpRequestException("No connection.");
        using var updates = Make(UpdateRoute.ReplaceInPlace);

        _ = await updates.LookWhenDue().ToTask();
        var quiet = updates.StatusText;
        _releases.Clock.Now += UpdateLooks.RetryDelay;
        _ = await updates.LookWhenDue().ToTask();
        var retried = _releases.Looks;
        _releases.Clock.Now += UpdateLooks.RetryDelay;
        _ = await updates.LookWhenDue().ToTask();

        await Assert.That(quiet).IsEmpty();
        await Assert.That(retried).IsEqualTo(_releases.Looks);
        await Assert.That(_releases.Looks).IsEqualTo(1 + 1);
    }

    /// <summary>Verifies that a look the reader asked for counts as the day's look.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task LookNow_CountsAsTheDaysLook()
    {
        using var updates = Make(UpdateRoute.ReplaceInPlace);

        _ = await updates.LookNow().ToTask();
        _ = await updates.LookWhenDue().ToTask();

        await Assert.That(_releases.Looks).IsEqualTo(1);
    }

    /// <summary>Verifies that the banner tells of a new release, closes for that release only, and leaves the tool bar button.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Banner_ShowsOnceForEachRelease()
    {
        using var updates = Make(UpdateRoute.ReplaceInPlace);
        _ = await updates.LookNow().ToTask();
        var shown = updates.IsBannerShown;
        var text = updates.BannerText;

        _ = await updates.CloseBannerCommand.Execute().ToTask();
        var closed = updates.IsBannerShown;
        var saved = new SettingsStore(_services!.SettingsStore.FilePath).Load().ClosedUpdateBannerVersion;
        var buttonStays = updates.IsOffered;
        _releases.Offer = FakeReleases.Release("1.4.0");
        _ = await updates.LookNow().ToTask();

        await Assert.That(shown).IsTrue();
        await Assert.That(text).IsEqualTo("Version 1.3.0 of Hyper PDF Viewer is out.");
        await Assert.That(closed).IsFalse();
        await Assert.That(saved).IsEqualTo(NewerTag);
        await Assert.That(buttonStays).IsTrue();
        await Assert.That(updates.IsBannerShown).IsTrue();
    }

    /// <summary>Verifies that a skipped release shows no banner.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Banner_HidesForASkippedRelease()
    {
        using var updates = Make(UpdateRoute.ReplaceInPlace);
        _ = await updates.LookNow().ToTask();

        _ = await updates.SkipCommand.Execute().ToTask();

        await Assert.That(updates.IsBannerShown).IsFalse();
    }

    /// <summary>Makes the view model of a copy that updates by a route.</summary>
    /// <param name="route">The route.</param>
    /// <returns>The view model.</returns>
    private UpdatesViewModel Make(UpdateRoute route)
    {
        _services = new(new SettingsStore(Path.Combine(_test.Directory, "updates-settings.json")), new HyperPdfEngine(), new FallbackPlatform(), TestHeads.Create())
        {
            Updates = _releases.Setup(route, Path.Combine(_test.Directory, "updates")),
        };
        return new(_services);
    }
}
