// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;
using BenchmarkDotNet.Attributes;
using HyperPdf.Core.Updates;
using HyperPdf.Http.Updates;
using ReactiveUI.Primitives;

namespace HyperPdf.Benchmarks;

/// <summary>
/// The work a window left open does each hour when the day's look for new versions was already made: it finds the look is not due
/// in the file every window shares, then offers the release from the list the last look kept, which has not changed since it was read.
/// </summary>
public class UpdateLookScheduleBenchmarks
{
    /// <summary>The running version, older than the kept release.</summary>
    private static readonly ReleaseVersion Running = new(1, 2, 0, string.Empty);

    /// <summary>An AppImage install on an x64 computer.</summary>
    private static readonly UpdateTarget AppImage = new(InstallKind.AppImage, UpdateRoute.ReplaceInPlace, Architecture.X64, "/home/reader/HyperPDF.AppImage");

    /// <summary>Takes the offer each measured operation gives.</summary>
    private readonly OfferTaken _taken = new();

    /// <summary>The folder the files are in.</summary>
    private string _folder = string.Empty;

    /// <summary>The file of the last look.</summary>
    private string _record = string.Empty;

    /// <summary>The time the look was made.</summary>
    private DateTimeOffset _lookedAt;

    /// <summary>Reads the kept list.</summary>
    private UpdateDownloader _downloader = null!;

    /// <summary>Records a look and keeps a release list outside the measured operations, and reads the list once as the first hour did.</summary>
    /// <returns>A task that completes once the files are ready.</returns>
    [GlobalSetup]
    public async Task SetupAsync()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"hyperpdf-look-bench-{Guid.NewGuid():N}");
        _record = Path.Combine(_folder, "last-look");
        _lookedAt = TimeProvider.System.GetUtcNow();
        UpdateLooks.Record(_record, _lookedAt);
        var list = Path.Combine(_folder, "releases.json");
        await File.WriteAllTextAsync(
            list,
            """
            [{ "tag_name": "1.3.0", "html_url": "https://github.com/glennawatson/HyperPDF/releases/tag/1.3.0", "draft": false, "prerelease": false,
               "assets": [{ "name": "HyperPDF-1.3.0-x86_64.AppImage", "browser_download_url": "https://github.com/glennawatson/HyperPDF/releases/download/1.3.0/HyperPDF-1.3.0-x86_64.AppImage",
                            "size": 5, "digest": "sha256:2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824" }] }]
            """).ConfigureAwait(false);
        _downloader = new(list);
        _ = await _downloader.Remembered(Running, AppImage).ToTask().ConfigureAwait(false);
    }

    /// <summary>Deletes the files.</summary>
    [GlobalCleanup]
    public void Cleanup()
    {
        _downloader.Dispose();
        Directory.Delete(_folder, true);
    }

    /// <summary>Finds the day's look was already made.</summary>
    /// <returns>Whether this window would look, which is never.</returns>
    [Benchmark]
    public bool ClaimWhenNotDue() => UpdateLooks.TryClaim(_record, _lookedAt.AddHours(1));

    /// <summary>Offers the release from the kept list, which has not changed since it was last read, as the hourly look takes it.</summary>
    /// <returns>The size of the file offered.</returns>
    [Benchmark]
    public long RememberUnchangedList()
    {
        using var subscription = _downloader.Remembered(Running, AppImage).Subscribe(_taken);
        return _taken.Offer?.Asset?.Bytes ?? 0;
    }

    /// <summary>Keeps what a signal gave, reused by every measured operation.</summary>
    private sealed class OfferTaken : IObserver<UpdateOffer?>
    {
        /// <summary>Gets the offer last given.</summary>
        internal UpdateOffer? Offer { get; private set; }

        /// <inheritdoc/>
        public void OnCompleted()
        {
        }

        /// <inheritdoc/>
        public void OnError(Exception error) => throw error;

        /// <inheritdoc/>
        public void OnNext(UpdateOffer? value) => Offer = value;
    }
}
