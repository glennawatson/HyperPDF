// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using HyperPdf.Core.Updates;

namespace HyperPdf.Http.Updates;

/// <summary>Picks the release to offer from GitHub's list, and the file of it this copy of the viewer updates from.</summary>
internal static class ReleaseChoice
{
    /// <summary>Where every file of this repository's releases downloads from; a file anywhere else is never downloaded.</summary>
    internal const string DownloadPrefix = "https://github.com/glennawatson/HyperPDF/releases/download/";

    /// <summary>The release page used when a release names none.</summary>
    private const string TagPagePrefix = "https://github.com/glennawatson/HyperPDF/releases/tag/";

    /// <summary>What a SHA-256 digest starts with.</summary>
    private const string Sha256Prefix = "sha256:";

    /// <summary>The characters in a SHA-256 hash written as hexadecimal.</summary>
    private const int Sha256Chars = 64;

    /// <summary>The characters a hexadecimal hash is written with.</summary>
    private static readonly SearchValues<char> HexDigits = SearchValues.Create("0123456789abcdefABCDEF");

    /// <summary>Picks the newest release newer than the one running. Pre-releases are offered only to a copy that is itself a pre-release.</summary>
    /// <param name="releases">GitHub's list.</param>
    /// <param name="current">The running version.</param>
    /// <param name="target">This copy of the viewer.</param>
    /// <returns>The release, or <see langword="null"/> when the running version is the newest.</returns>
    internal static UpdateOffer? Choose(GitHubRelease[] releases, in ReleaseVersion current, UpdateTarget target)
    {
        var takesPreReleases = !string.IsNullOrEmpty(current.PreRelease);
        GitHubRelease? best = null;
        var bestVersion = current;
        foreach (var release in releases)
        {
            if (!IsNewer(release, takesPreReleases, bestVersion, out var version))
            {
                continue;
            }

            best = release;
            bestVersion = version;
        }

        if (best?.TagName is not { } chosen)
        {
            return null;
        }

        // The release workflow tags each release with its version and names its files with the same text.
        var name = ReleaseAssetNames.For(target, chosen);
        return new(bestVersion, chosen, PageOf(best, chosen), name is null ? null : AssetNamed(best.Assets, name));
    }

    /// <summary>Finds a release file by name, with a SHA-256 to check it by and an address in this repository's releases.</summary>
    /// <param name="assets">The release's files.</param>
    /// <param name="name">The file's name.</param>
    /// <returns>The file, or <see langword="null"/> when the release has no such file that can be checked.</returns>
    internal static UpdateAsset? AssetNamed(GitHubReleaseAsset[]? assets, string name)
    {
        foreach (var asset in assets ?? [])
        {
            if (string.Equals(asset.Name, name, StringComparison.Ordinal)
                && asset.BrowserDownloadUrl is { } address
                && address.StartsWith(DownloadPrefix, StringComparison.Ordinal)
                && Uri.TryCreate(address, UriKind.Absolute, out var uri)
                && asset.Size > 0
                && Sha256Of(asset.Digest) is { } sha256)
            {
                return new(name, uri, asset.Size, sha256);
            }
        }

        return null;
    }

    /// <summary>Reads the SHA-256 from a GitHub digest.</summary>
    /// <param name="digest">The digest, such as <c>sha256:ab12…</c>.</param>
    /// <returns>The hash in lower case hexadecimal, or <see langword="null"/> when the digest is missing or not SHA-256.</returns>
    internal static string? Sha256Of(string? digest)
    {
        if (digest is null || !digest.StartsWith(Sha256Prefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var hex = digest.AsSpan(Sha256Prefix.Length);
        if (hex.Length != Sha256Chars || hex.ContainsAnyExcept(HexDigits))
        {
            return null;
        }

        Span<char> lower = stackalloc char[Sha256Chars];
        _ = hex.ToLowerInvariant(lower);
        return new(lower);
    }

    /// <summary>Determines whether a release can be offered and is newer than the best found so far.</summary>
    /// <param name="release">The release.</param>
    /// <param name="takesPreReleases">Whether pre-releases may be offered.</param>
    /// <param name="best">The newest version found so far, starting at the running one.</param>
    /// <param name="version">The release's version.</param>
    /// <returns><see langword="true"/> when it is the newest so far.</returns>
    private static bool IsNewer(GitHubRelease release, bool takesPreReleases, in ReleaseVersion best, out ReleaseVersion version)
    {
        version = default;

        // A pre-release a full release never takes is passed over before its version is read, which would copy its identifiers.
        return !release.Draft
            && release.TagName is { Length: > 0 } tag
            && (takesPreReleases || (!release.Prerelease && !ReleaseVersions.HasPreRelease(tag)))
            && ReleaseVersions.TryParse(tag, out version)
            && ReleaseVersions.Compare(version, best) > 0;
    }

    /// <summary>Gets a release's web page.</summary>
    /// <param name="release">The release.</param>
    /// <param name="tag">Its tag.</param>
    /// <returns>The page GitHub named, or the tag's page when it named no secure one.</returns>
    private static Uri PageOf(GitHubRelease release, string tag) =>
        Uri.TryCreate(release.HtmlUrl, UriKind.Absolute, out var html) && html.Scheme == Uri.UriSchemeHttps ? html : new(TagPagePrefix + Uri.EscapeDataString(tag));
}
