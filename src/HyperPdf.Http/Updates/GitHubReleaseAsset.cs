// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Http.Updates;

/// <summary>The parts of a GitHub release file the update check reads.</summary>
/// <param name="Name">The file's name.</param>
/// <param name="BrowserDownloadUrl">Where the file downloads from.</param>
/// <param name="Size">The file's size in bytes.</param>
/// <param name="Digest">The hash GitHub took of the file when it was uploaded, such as <c>sha256:…</c>; missing on files uploaded before GitHub kept them.</param>
internal sealed record GitHubReleaseAsset(string? Name, string? BrowserDownloadUrl, long Size, string? Digest);
