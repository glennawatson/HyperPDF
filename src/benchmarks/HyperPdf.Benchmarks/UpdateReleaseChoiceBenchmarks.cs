// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.InteropServices;
using BenchmarkDotNet.Attributes;
using HyperPdf.Core.Updates;
using HyperPdf.Http.Updates;

namespace HyperPdf.Benchmarks;

/// <summary>
/// Picks the release to offer from a list the size GitHub sends, 30 releases: voice model releases with tags that are not versions,
/// pre-releases and full releases, each with the twelve files a viewer release has.
/// </summary>
public class UpdateReleaseChoiceBenchmarks
{
    /// <summary>The releases in the list.</summary>
    private const int Releases = 30;

    /// <summary>Every this many releases is a voice model release.</summary>
    private const int VoiceEvery = 7;

    /// <summary>Every this many releases is a pre-release.</summary>
    private const int PreReleaseEvery = 3;

    /// <summary>The files of each release, as the release workflow names them.</summary>
    private static readonly string[] Files =
    [
        "HyperPDF-{0}-x86_64.AppImage", "HyperPDF-{0}-aarch64.AppImage", "hyperpdf_{0}_amd64.deb", "hyperpdf_{0}_arm64.deb",
        "hyperpdf-{0}-1.x86_64.rpm", "hyperpdf-{0}-1.aarch64.rpm", "hyperpdf-{0}-win-x64.msi", "hyperpdf-{0}-win-arm64.msi",
        "hyperpdf-{0}-win-x64.msix", "hyperpdf-{0}-win-arm64.msix", "hyperpdf-{0}-osx-arm64.dmg", "hyperpdf-{0}-osx-arm64.app.zip",
    ];

    /// <summary>The running version, older than every release in the list.</summary>
    private static readonly ReleaseVersion Running = new(1, 0, 0, string.Empty);

    /// <summary>An MSI install on an x64 computer.</summary>
    private static readonly UpdateTarget Msi = new(InstallKind.WindowsInstaller, UpdateRoute.SystemInstaller, Architecture.X64, string.Empty);

    /// <summary>GitHub's list.</summary>
    private GitHubRelease[] _releases = [];

    /// <summary>Builds the list outside the measured operation, newest first as GitHub sends it.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _releases = new GitHubRelease[Releases];
        for (var i = 0; i < Releases; i++)
        {
            var minor = Releases - i;
            var tag = (i % VoiceEvery, i % PreReleaseEvery) switch
            {
                (0, _) => string.Create(CultureInfo.InvariantCulture, $"voices-{minor}"),
                (_, 0) => string.Create(CultureInfo.InvariantCulture, $"1.{minor}.0-beta.1"),
                _ => string.Create(CultureInfo.InvariantCulture, $"1.{minor}.0"),
            };
            var assets = new GitHubReleaseAsset[Files.Length];
            for (var f = 0; f < Files.Length; f++)
            {
                var name = string.Format(CultureInfo.InvariantCulture, Files[f], tag);
                assets[f] = new(name, $"{ReleaseChoice.DownloadPrefix}{tag}/{name}", 1, "sha256:2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824");
            }

            _releases[i] = new(tag, $"https://github.com/glennawatson/HyperPDF/releases/tag/{tag}", false, tag.Contains('-', StringComparison.Ordinal), assets);
        }
    }

    /// <summary>Picks the newest full release and its MSI.</summary>
    /// <returns>The size of the file picked.</returns>
    [Benchmark]
    public long ChooseRelease() => ReleaseChoice.Choose(_releases, Running, Msi)?.Asset?.Bytes ?? 0;
}
