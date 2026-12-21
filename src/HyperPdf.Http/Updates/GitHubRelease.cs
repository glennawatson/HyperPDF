// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Http.Updates;

/// <summary>The parts of a GitHub release the update check reads; the rest of the reply is skipped.</summary>
/// <param name="TagName">The release's tag.</param>
/// <param name="HtmlUrl">The release's web page.</param>
/// <param name="Draft">Whether the release is a draft, which is never offered.</param>
/// <param name="Prerelease">Whether the release is marked as a pre-release.</param>
/// <param name="Assets">The release's files.</param>
internal sealed record GitHubRelease(string? TagName, string? HtmlUrl, bool Draft, bool Prerelease, GitHubReleaseAsset[]? Assets);
