// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using HyperPdf.Core.Updates;
using HyperPdf.Http.Updates;
using HyperPdf.ViewModels.Preferences;

namespace HyperPdf.ViewModels.Services;

/// <summary>How the viewer learns of new versions and puts them in place: this copy, its version, and how releases are checked and downloaded.</summary>
/// <param name="Target">This copy of the viewer, as an update sees it.</param>
/// <param name="Current">The running version.</param>
/// <param name="DownloadFolder">The folder new versions download into.</param>
/// <param name="Check">Asks GitHub for a release newer than the running one, giving <see langword="null"/> when there is none.</param>
/// <param name="Remembered">Finds a release newer than the running one in the list the last look kept, without asking GitHub.</param>
/// <param name="Download">Downloads and checks a release file into a folder, reporting the fraction done, and gives the file's path.</param>
/// <param name="Replace">Puts a downloaded version in place of this copy.</param>
/// <param name="LookRecord">The file every window reads to keep the viewer's own looks to one a day.</param>
/// <param name="Clock">The clock the day is measured on.</param>
[DebuggerDisplay("UpdateSetup: {Target.Kind} {Current}")]
public sealed record UpdateSetup(
    UpdateTarget Target,
    ReleaseVersion Current,
    string DownloadFolder,
    Func<ReleaseVersion, UpdateTarget, IObservable<UpdateOffer?>> Check,
    Func<ReleaseVersion, UpdateTarget, IObservable<UpdateOffer?>> Remembered,
    Func<UpdateAsset, string, IProgress<double>, IObservable<string>> Download,
    Func<UpdateTarget, string, CancellationToken, Task> Replace,
    string LookRecord,
    TimeProvider Clock) : IDisposable
{
    /// <summary>The version a build with no readable version is taken to be: a local build, which never looks by itself.</summary>
    private static readonly ReleaseVersion UnknownVersion = new(0, 0, 0, "alpha.0");

    /// <summary>The folder the viewer keeps what it learns of releases in, beside the voices and language packs.</summary>
    private static readonly string StateFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "hyperpdf");

    /// <summary>Gets the default download folder.</summary>
    public static string DefaultDownloadFolder { get; } = Path.Combine(StateFolder, "updates");

    /// <summary>Gets the checks and downloads owned by this setup, or <see langword="null"/> when a test supplies its own.</summary>
    private UpdateDownloader? Downloads { get; init; }

    /// <summary>Creates the setup of the running copy, which checks this repository's GitHub releases.</summary>
    /// <returns>The setup.</returns>
    public static UpdateSetup CreateDefault()
    {
        // Kept outside the download folder, which each new download empties.
        var lookFolder = Path.Combine(StateFolder, "update-check");
        var downloads = new UpdateDownloader(Path.Combine(lookFolder, "releases.json"));
        var target = InstallKinds.TargetOf(InstallKinds.ReadFacts(), RuntimeInformation.ProcessArchitecture, AppReplacement.CanReplace);
        var current = ReleaseVersions.TryParse(LicenceLists.ReadAppVersion(), out var read) ? read : UnknownVersion;
        return new(
            target,
            current,
            DefaultDownloadFolder,
            downloads.Check,
            downloads.Remembered,
            downloads.Download,
            AppReplacement.ReplaceAsync,
            Path.Combine(lookFolder, "last-look"),
            TimeProvider.System) { Downloads = downloads };
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => Downloads?.Dispose();
}
