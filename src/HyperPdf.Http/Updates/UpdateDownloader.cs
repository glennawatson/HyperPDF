// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using HyperPdf.Core.Updates;
using HyperPdf.Http.Remote;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;

namespace HyperPdf.Http.Updates;

/// <summary>
/// Asks GitHub for this repository's releases and downloads the file a copy of the viewer updates from. Each file is written to its own
/// <c>.part</c> file and kept only once it matches the SHA-256 GitHub published for it, so a broken or changed file is never installed.
/// </summary>
[DebuggerDisplay("Update checks and downloads")]
public sealed class UpdateDownloader : IDisposable
{
    /// <summary>How long a check waits for GitHub before it gives up.</summary>
    private static readonly TimeSpan CheckTimeout = TimeSpan.FromSeconds(30);

    /// <summary>The HTTP client of the release list.</summary>
    private readonly HttpClient _api = new() { BaseAddress = new("https://api.github.com"), Timeout = CheckTimeout };

    /// <summary>The generated release list client.</summary>
    private readonly IGitHubReleasesApi _releases;

    /// <summary>The HTTP clients of the release files.</summary>
    private readonly DownloadClients _clients = new();

    /// <summary>The files downloaded by this service.</summary>
    private readonly DownloadFiles _files = new();

    /// <summary>The reusable hashes owned by this service.</summary>
    private readonly DownloadHashes _hashes = new();

    /// <summary>The file GitHub's last list of releases is kept in.</summary>
    private readonly string _listFile;

    /// <summary>The list last read from <see cref="_listFile"/>, or <see langword="null"/> before the first read.</summary>
    private RememberedReleases? _remembered;

    /// <summary>Initializes a new instance of the <see cref="UpdateDownloader"/> class.</summary>
    /// <param name="listFile">The file GitHub's last list of releases is kept in, shared by every window.</param>
    public UpdateDownloader(string listFile)
    {
        ArgumentException.ThrowIfNullOrEmpty(listFile);
        _listFile = listFile;
        _releases = RefitClients.CreateGitHubReleasesApi(_api);
    }

    /// <summary>Asks GitHub for a release newer than the one running, and keeps its list of releases for <see cref="Remembered"/>.</summary>
    /// <param name="current">The running version.</param>
    /// <param name="target">This copy of the viewer.</param>
    /// <returns>
    /// A cold signal giving the newer release once, or <see langword="null"/> when the running one is the newest; unsubscribing cancels
    /// the request. It fails with <see cref="HttpRequestException"/> when GitHub cannot be reached or refuses, and with
    /// <see cref="InvalidDataException"/> when its answer cannot be read.
    /// </returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<UpdateOffer?> Check(ReleaseVersion current, UpdateTarget target) => Check(_releases, _listFile, current, target);

    /// <summary>Finds a release newer than the one running in the list the last look kept, without asking GitHub.</summary>
    /// <param name="current">The running version.</param>
    /// <param name="target">This copy of the viewer.</param>
    /// <returns>
    /// A signal giving the newer release once, or <see langword="null"/> when there is none or no list is kept. The file's time is read
    /// when this is called, and a list unchanged since the last read gives the same offer at once.
    /// </returns>
    public IObservable<UpdateOffer?> Remembered(ReleaseVersion current, UpdateTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);

        // Each hour of the day reads a file that has not changed, so the offer made from it the first time is given again.
        return File.Exists(_listFile) && File.GetLastWriteTimeUtc(_listFile) is var written
            && Volatile.Read(ref _remembered) is { } kept && kept.WrittenAt == written && kept.Current == current && kept.Target.Equals(target)
            ? kept.Offered
            : ReadRemembered(current, target);
    }

    /// <summary>Downloads a release file into a folder and checks it against its SHA-256.</summary>
    /// <param name="asset">The file.</param>
    /// <param name="folder">The folder to keep it in.</param>
    /// <param name="progress">Receives the fraction done, 0 to 1.</param>
    /// <returns>
    /// A cold signal giving the downloaded file's path once; unsubscribing stops the download and deletes the partial file. It fails with
    /// <see cref="HttpRequestException"/> when the server fails the request and with <see cref="InvalidDataException"/> when the file does not match its SHA-256.
    /// </returns>
    public IObservable<string> Download(UpdateAsset asset, string folder, IProgress<double> progress)
    {
        ArgumentNullException.ThrowIfNull(asset);
        return Signal.Defer(() => Download(_clients.For(asset.Address), asset, folder, progress));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _api.Dispose();
        _clients.Dispose();
        _hashes.Dispose();
    }

    /// <summary>Asks a release list client for a release newer than the one running.</summary>
    /// <param name="api">The client.</param>
    /// <param name="listFile">The file the list of releases is kept in.</param>
    /// <param name="current">The running version.</param>
    /// <param name="target">This copy of the viewer.</param>
    /// <returns>A cold signal giving the newer release, or <see langword="null"/>, once.</returns>
    internal static IObservable<UpdateOffer?> Check(IGitHubReleasesApi api, string listFile, ReleaseVersion current, UpdateTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        return api.Releases()
            .WithHttpFailures()
            .SelectMany(response => Signal.FromAsync(async token =>
            {
                var releases = await ReadAsync(response, token).ConfigureAwait(false);
                await ReleaseListFile.SaveAsync(listFile, releases, token).ConfigureAwait(false);
                return releases;
            }))
            .Select(releases => ReleaseChoice.Choose(releases, current, target));
    }

    /// <summary>Downloads a release file through a given client.</summary>
    /// <param name="api">A client whose base address is the file's host.</param>
    /// <param name="asset">The file.</param>
    /// <param name="folder">The folder to keep it in.</param>
    /// <param name="progress">Receives the fraction done, 0 to 1.</param>
    /// <returns>A cold signal giving the downloaded file's path once.</returns>
    internal IObservable<string> Download(IRemoteDocumentApi api, UpdateAsset asset, string folder, IProgress<double> progress)
    {
        ArgumentNullException.ThrowIfNull(api);
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentException.ThrowIfNullOrEmpty(folder);
        ArgumentNullException.ThrowIfNull(progress);
        var file = _files.For(folder, asset.Name);
        var step = new DownloadProgress(progress, 0, asset.Bytes);
        return VerifiedDownload.Download(api, RefitClients.RequestPathOf(asset.Address), file, asset.Sha256, _hashes, step)
            .Select(_ =>
            {
                step.Complete();
                return file.Target;
            });
    }

    /// <summary>Reads the release list from GitHub's answer, which is disposed here.</summary>
    /// <param name="response">The answer.</param>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>The releases.</returns>
    /// <exception cref="HttpRequestException">Thrown when GitHub refused the request, for example after too many checks from one address.</exception>
    /// <exception cref="InvalidDataException">Thrown when the answer is not a release list.</exception>
    private static async Task<GitHubRelease[]> ReadAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        using (response)
        {
            _ = response.EnsureSuccessStatusCode();
            var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            await using (stream.ConfigureAwait(false))
            {
                try
                {
                    return await JsonSerializer.DeserializeAsync(stream, UpdateJsonContext.Default.GitHubReleaseArray, cancellationToken).ConfigureAwait(false) ?? [];
                }
                catch (JsonException error)
                {
                    throw new InvalidDataException("GitHub's list of releases could not be read.", error);
                }
            }
        }
    }

    /// <summary>Reads the kept list in a signal; apart from <see cref="Remembered"/>, so its fast path makes no closure.</summary>
    /// <param name="current">The running version.</param>
    /// <param name="target">This copy of the viewer.</param>
    /// <returns>A cold signal giving the newer release once.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<UpdateOffer?> ReadRemembered(ReleaseVersion current, UpdateTarget target) =>
        Signal.FromAsync(token => RememberAsync(current, target, token));

    /// <summary>Reads the kept list and chooses from it, keeping the offer for the hours after.</summary>
    /// <param name="current">The running version.</param>
    /// <param name="target">This copy of the viewer.</param>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>The newer release, or <see langword="null"/> when there is none or no readable list is kept.</returns>
    private async Task<UpdateOffer?> RememberAsync(ReleaseVersion current, UpdateTarget target, CancellationToken cancellationToken)
    {
        if (!File.Exists(_listFile))
        {
            return null;
        }

        var written = File.GetLastWriteTimeUtc(_listFile);
        if (await ReleaseListFile.LoadAsync(_listFile, cancellationToken).ConfigureAwait(false) is not { } releases)
        {
            return null;
        }

        var offer = ReleaseChoice.Choose(releases, current, target);
        Volatile.Write(ref _remembered, new(written, current, target, Signal.Return(offer)));
        return offer;
    }
}
