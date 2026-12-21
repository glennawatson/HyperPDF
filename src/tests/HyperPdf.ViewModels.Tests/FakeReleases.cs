// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;
using HyperPdf.Core.Updates;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Stands in for GitHub's releases and the file system an update writes to, so no test reaches the network or replaces a program.</summary>
internal sealed class FakeReleases
{
    /// <summary>The AppImage file or bundle the fake copy replaces in place.</summary>
    internal const string ReplacedPath = "/home/reader/HyperPDF.AppImage";

    /// <summary>The version the fake copy runs.</summary>
    internal static readonly ReleaseVersion Running = new(1, 2, 0, string.Empty);

    /// <summary>Gets or sets the release a look finds, or <see langword="null"/> when the copy is the newest.</summary>
    internal UpdateOffer? Offer { get; set; }

    /// <summary>Gets or sets the release the list kept by the last look offers, which may have been made by another window.</summary>
    internal UpdateOffer? Kept { get; set; }

    /// <summary>Gets the clock the day is measured on.</summary>
    internal FakeClock Clock { get; } = new();

    /// <summary>Gets or sets the failure a look gives, or <see langword="null"/> when it succeeds.</summary>
    internal Exception? LookFailure { get; set; }

    /// <summary>Gets or sets the failure a download gives, or <see langword="null"/> when it succeeds.</summary>
    internal Exception? DownloadFailure { get; set; }

    /// <summary>Gets the files put in place of the copy.</summary>
    internal List<string> Replaced { get; } = [];

    /// <summary>Gets how many times GitHub was asked.</summary>
    internal int Looks { get; private set; }

    /// <summary>Gets the file of the last look for a download folder.</summary>
    /// <param name="folder">The download folder.</param>
    /// <returns>The file, beside the folder, which each download empties.</returns>
    internal static string LookRecordFor(string folder) => $"{folder}-last-look";

    /// <summary>Makes a setup that never finds a release, for tests that do not look.</summary>
    /// <param name="folder">The download folder.</param>
    /// <returns>The setup.</returns>
    internal static UpdateSetup None(string folder) => new FakeReleases().Setup(UpdateRoute.DownloadPage, folder);

    /// <summary>Makes a release newer than the running one, with a file for this copy.</summary>
    /// <param name="tag">The release's tag.</param>
    /// <returns>The release.</returns>
    internal static UpdateOffer Release(string tag)
    {
        _ = ReleaseVersions.TryParse(tag, out var version);
        var page = new Uri($"https://github.com/glennawatson/HyperPDF/releases/tag/{tag}");
        var file = new Uri($"https://github.com/glennawatson/HyperPDF/releases/download/{tag}/HyperPDF-{tag}-x86_64.AppImage");
        return new(version, tag, page, new($"HyperPDF-{tag}-x86_64.AppImage", file, 1, "00"));
    }

    /// <summary>Makes the setup of an AppImage copy that updates by a route.</summary>
    /// <param name="route">How a new version reaches it.</param>
    /// <param name="folder">The download folder.</param>
    /// <returns>The setup.</returns>
    internal UpdateSetup Setup(UpdateRoute route, string folder) =>
        new(
            new(InstallKind.AppImage, route, Architecture.X64, route == UpdateRoute.ReplaceInPlace ? ReplacedPath : string.Empty),
            Running,
            folder,
            Look,
            Remember,
            Download,
            ReplaceAsync,
            LookRecordFor(folder),
            Clock);

    /// <summary>Gives the release set for the test.</summary>
    /// <param name="current">The running version.</param>
    /// <param name="target">The copy.</param>
    /// <returns>A signal giving the release once.</returns>
    private IObservable<UpdateOffer?> Look(ReleaseVersion current, UpdateTarget target)
    {
        Looks++;
        return LookFailure is { } failure ? Signal.Throw<UpdateOffer?>(failure) : Signal.Return(Offer);
    }

    /// <summary>Gives the release the kept list offers.</summary>
    /// <param name="current">The running version.</param>
    /// <param name="target">The copy.</param>
    /// <returns>A signal giving the release once.</returns>
    private IObservable<UpdateOffer?> Remember(ReleaseVersion current, UpdateTarget target) => Signal.Return(Kept);

    /// <summary>Writes the release file into the folder.</summary>
    /// <param name="asset">The file.</param>
    /// <param name="folder">The folder.</param>
    /// <param name="progress">Receives the fraction done.</param>
    /// <returns>A signal giving the file's path once.</returns>
    private IObservable<string> Download(UpdateAsset asset, string folder, IProgress<double> progress)
    {
        if (DownloadFailure is { } failure)
        {
            return Signal.Throw<string>(failure);
        }

        _ = Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, asset.Name);
        File.WriteAllText(path, asset.Name);
        progress.Report(1D);
        return Signal.Return(path);
    }

    /// <summary>Records the file put in place of the copy.</summary>
    /// <param name="target">The copy.</param>
    /// <param name="downloaded">The downloaded file.</param>
    /// <param name="cancellationToken">Not used.</param>
    /// <returns>A completed task.</returns>
    private Task ReplaceAsync(UpdateTarget target, string downloaded, CancellationToken cancellationToken)
    {
        Replaced.Add(downloaded);
        return Task.CompletedTask;
    }
}
