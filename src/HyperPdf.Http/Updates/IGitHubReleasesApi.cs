// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Refit;

namespace HyperPdf.Http.Updates;

/// <summary>The GitHub REST endpoint that lists this repository's releases. It needs no sign-in and is sent nothing about the reader.</summary>
[Headers("User-Agent: HyperPDF", "Accept: application/vnd.github+json", "X-GitHub-Api-Version: 2022-11-28")]
public interface IGitHubReleasesApi
{
    /// <summary>Lists the newest releases, newest first. The voice and model releases are in the list too, and have tags that are not versions.</summary>
    /// <returns>A cold signal giving the response once, which the subscriber disposes; unsubscribing cancels the request.</returns>
    [Get("/repos/glennawatson/HyperPDF/releases?per_page=30")]
    IObservable<HttpResponseMessage> Releases();
}
