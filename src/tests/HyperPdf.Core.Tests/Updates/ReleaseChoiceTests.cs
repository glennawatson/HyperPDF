// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;
using HyperPdf.Core.Updates;
using HyperPdf.Http.Updates;

namespace HyperPdf.Core.Tests.Updates;

/// <summary>Checks which release is offered, and that only a checked file from this repository's releases is ever downloaded.</summary>
public sealed class ReleaseChoiceTests
{
    /// <summary>A SHA-256 written as GitHub writes digests.</summary>
    private const string Digest = "sha256:ABCDEF0123456789abcdef0123456789abcdef0123456789abcdef0123456789";

    /// <summary>The size of the files in these tests.</summary>
    private const long Size = 1234;

    /// <summary>The tag of the full release newer than the running one.</summary>
    private const string NewerTag = "1.3.0";

    /// <summary>The tag of the newest pre-release.</summary>
    private const string BetaTag = "1.4.0-beta.1";

    /// <summary>A running copy that is itself a pre-release.</summary>
    private static readonly ReleaseVersion RunningBeta = new(1, 3, 0, "beta.2");

    /// <summary>An MSI install on an x64 computer.</summary>
    private static readonly UpdateTarget Msi = new(InstallKind.WindowsInstaller, UpdateRoute.SystemInstaller, Architecture.X64, string.Empty);

    /// <summary>The running version in most tests.</summary>
    private static readonly ReleaseVersion Running = new(1, 2, 0, string.Empty);

    /// <summary>Verifies that the newest full release is offered with its MSI, from a list that also holds voices, drafts and pre-releases.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Choose_OffersTheNewestFullRelease()
    {
        GitHubRelease[] releases =
        [
            Release("voices-2"),
            Release("1.5.0") with { Draft = true },
            Release(BetaTag) with { Prerelease = true },
            Release(NewerTag),
            Release("1.1.0"),
        ];

        var offer = ReleaseChoice.Choose(releases, Running, Msi);

        await Assert.That(offer).IsNotNull();
        await Assert.That(offer!.Tag).IsEqualTo(NewerTag);
        await Assert.That(offer.ReleasePage.AbsoluteUri).IsEqualTo("https://github.com/glennawatson/HyperPDF/releases/tag/1.3.0");
        await Assert.That(offer.Asset!.Name).IsEqualTo("hyperpdf-1.3.0-win-x64.msi");
        await Assert.That(offer.Asset.Sha256).IsEqualTo("abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789");
        await Assert.That(offer.Asset.Bytes).IsEqualTo(Size);
    }

    /// <summary>Verifies that a copy that is itself a pre-release is offered pre-releases.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Choose_OffersPreReleasesToPreReleases()
    {
        GitHubRelease[] releases = [Release(NewerTag), Release(BetaTag) with { Prerelease = true }];

        var offer = ReleaseChoice.Choose(releases, RunningBeta, Msi);

        await Assert.That(offer!.Tag).IsEqualTo(BetaTag);
    }

    /// <summary>Verifies that nothing is offered when the running version is the newest.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Choose_OffersNothingWhenNewest() =>
        await Assert.That(ReleaseChoice.Choose([Release("1.2.0"), Release("1.1.9")], Running, Msi)).IsNull();

    /// <summary>Verifies that a release is offered without a file when its file has no digest or lives outside this repository's releases.</summary>
    /// <param name="address">Where the file downloads from.</param>
    /// <param name="digest">GitHub's digest of it.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments("https://github.com/glennawatson/HyperPDF/releases/download/1.3.0/hyperpdf-1.3.0-win-x64.msi", null)]
    [Arguments("https://github.com/glennawatson/HyperPDF/releases/download/1.3.0/hyperpdf-1.3.0-win-x64.msi", "sha512:abc")]
    [Arguments("https://example.com/glennawatson/HyperPDF/releases/download/1.3.0/hyperpdf-1.3.0-win-x64.msi", Digest)]
    [Arguments("http://github.com/glennawatson/HyperPDF/releases/download/1.3.0/hyperpdf-1.3.0-win-x64.msi", Digest)]
    public async Task Choose_LeavesOutFilesThatCannotBeChecked(string address, string? digest)
    {
        var release = Release(NewerTag) with { Assets = [new("hyperpdf-1.3.0-win-x64.msi", address, Size, digest)] };

        var offer = ReleaseChoice.Choose([release], Running, Msi);

        await Assert.That(offer!.Tag).IsEqualTo(NewerTag);
        await Assert.That(offer.Asset).IsNull();
    }

    /// <summary>Verifies that a route that downloads nothing is offered no file.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Choose_OffersNoFileToTheDownloadPageRoute()
    {
        var offer = ReleaseChoice.Choose([Release(NewerTag)], Running, new(InstallKind.Portable, UpdateRoute.DownloadPage, Architecture.X64, string.Empty));

        await Assert.That(offer!.Asset).IsNull();
    }

    /// <summary>Verifies that only a whole SHA-256 digest is read.</summary>
    /// <param name="digest">The digest.</param>
    /// <param name="sha256">The hash expected, or <see langword="null"/>.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(Digest, "abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789")]
    [Arguments("sha256:abc", null)]
    [Arguments("sha256:zzcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789", null)]
    [Arguments("md5:abcdef0123456789abcdef0123456789", null)]
    [Arguments(null, null)]
    public async Task Sha256Of_ReadsOnlyWholeHashes(string? digest, string? sha256) =>
        await Assert.That(ReleaseChoice.Sha256Of(digest)).IsEqualTo(sha256);

    /// <summary>Makes a release with the MSI file every release has.</summary>
    /// <param name="tag">The release's tag.</param>
    /// <returns>The release.</returns>
    private static GitHubRelease Release(string tag)
    {
        var msi = $"hyperpdf-{tag}-win-x64.msi";
        return new(tag, $"https://github.com/glennawatson/HyperPDF/releases/tag/{tag}", false, false, [new(msi, $"{ReleaseChoice.DownloadPrefix}{tag}/{msi}", Size, Digest)]);
    }
}
