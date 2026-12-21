// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using HyperPdf.Core.Updates;
using HyperPdf.Http;
using HyperPdf.Http.Updates;
using ReactiveUI.Primitives;

namespace HyperPdf.Core.Tests.Updates;

/// <summary>Checks the release list is read from GitHub's answer and that a release file is kept only when it matches its digest.</summary>
public sealed class UpdateDownloaderTests : IDisposable
{
    /// <summary>A trimmed copy of GitHub's answer: a voice release, a newer pre-release and a full release with its AppImage.</summary>
    private static readonly byte[] ReleaseList = """
        [
          { "tag_name": "voices-2", "html_url": "https://github.com/glennawatson/HyperPDF/releases/tag/voices-2", "draft": false, "prerelease": false, "assets": [] },
          { "tag_name": "2.0.0-rc.1", "html_url": "https://github.com/glennawatson/HyperPDF/releases/tag/2.0.0-rc.1", "draft": false, "prerelease": true, "assets": [] },
          {
            "tag_name": "1.3.0",
            "html_url": "https://github.com/glennawatson/HyperPDF/releases/tag/1.3.0",
            "draft": false,
            "prerelease": false,
            "body": "What changed.",
            "assets": [
              {
                "name": "HyperPDF-1.3.0-x86_64.AppImage",
                "browser_download_url": "https://github.com/glennawatson/HyperPDF/releases/download/1.3.0/HyperPDF-1.3.0-x86_64.AppImage",
                "size": 5,
                "digest": "sha256:2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824"
              }
            ]
          }
        ]
        """u8.ToArray();

    /// <summary>The host of GitHub's REST endpoints.</summary>
    private static readonly Uri ApiHost = new("https://api.github.com");

    /// <summary>The running version.</summary>
    private static readonly ReleaseVersion Running = new(1, 2, 0, string.Empty);

    /// <summary>A body that matches no digest.</summary>
    private static readonly byte[] Damaged = [9, 9, 9];

    /// <summary>An AppImage install on an x64 computer.</summary>
    private static readonly UpdateTarget AppImage = new(InstallKind.AppImage, UpdateRoute.ReplaceInPlace, Architecture.X64, "/home/reader/HyperPDF.AppImage");

    /// <summary>The folder of each test, deleted afterwards.</summary>
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"hyperpdf-updates-{Guid.NewGuid():N}");

    /// <summary>Gets the file the release list is kept in.</summary>
    private string ListFile => Path.Combine(_folder, "check", "releases.json");

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }

    /// <summary>Verifies that GitHub's list is asked for and the full release with this copy's file is offered.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Check_ReadsGitHubsList()
    {
        using var handler = new FakeHandler(HttpStatusCode.OK, ReleaseList);

        var offer = await UpdateDownloader.Check(Releases(handler), ListFile, Running, AppImage).ToTask();

        await Assert.That(handler.Requested).IsEqualTo("/repos/glennawatson/HyperPDF/releases?per_page=30");
        await Assert.That(handler.UserAgent).IsEqualTo("HyperPDF");
        await Assert.That(offer!.Tag).IsEqualTo("1.3.0");
        await Assert.That(offer.Asset!.Name).IsEqualTo("HyperPDF-1.3.0-x86_64.AppImage");
    }

    /// <summary>Verifies that GitHub refusing the request, for example after too many checks, fails as a request failure.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Check_ReportsARefusal()
    {
        using var handler = new FakeHandler(HttpStatusCode.Forbidden, []);

        await Assert.That(() => UpdateDownloader.Check(Releases(handler), ListFile, Running, AppImage).ToTask())
            .Throws<HttpRequestException>();
        await Assert.That(File.Exists(ListFile)).IsFalse();
    }

    /// <summary>Verifies that the list a look fetched is kept, so another window offers the same release without asking GitHub.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Check_KeepsTheListForOtherWindows()
    {
        using var handler = new FakeHandler(HttpStatusCode.OK, ReleaseList);
        _ = await UpdateDownloader.Check(Releases(handler), ListFile, Running, AppImage).ToTask();
        using var otherWindow = new UpdateDownloader(ListFile);

        var offer = await otherWindow.Remembered(Running, AppImage).ToTask();
        var again = await otherWindow.Remembered(Running, AppImage).ToTask();

        await Assert.That(offer!.Tag).IsEqualTo("1.3.0");
        await Assert.That(offer.Asset!.Sha256).IsEqualTo("2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824");
        await Assert.That(again).IsEqualTo(offer);
    }

    /// <summary>Verifies that no release is offered before any look kept a list, or when the kept list is damaged.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Remembered_OffersNothingWithoutAReadableList()
    {
        using var downloader = new UpdateDownloader(ListFile);
        var none = await downloader.Remembered(Running, AppImage).ToTask();
        _ = Directory.CreateDirectory(Path.GetDirectoryName(ListFile)!);
        await File.WriteAllBytesAsync(ListFile, Damaged);

        var damaged = await downloader.Remembered(Running, AppImage).ToTask();

        await Assert.That(none).IsNull();
        await Assert.That(damaged).IsNull();
    }

    /// <summary>Verifies that an answer that is not a release list fails as data that cannot be read.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Check_ReportsAnUnreadableAnswer()
    {
        using var handler = new FakeHandler(HttpStatusCode.OK, "{ not json"u8.ToArray());

        await Assert.That(() => UpdateDownloader.Check(Releases(handler), ListFile, Running, AppImage).ToTask())
            .Throws<InvalidDataException>();
    }

    /// <summary>Verifies that a file that matches its digest is kept, with progress reported to the end.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Download_KeepsAFileThatMatches()
    {
        byte[] content = [1, 2, 3, 4, 5, 6, 7, 8];
        using var downloader = new UpdateDownloader(ListFile);
        using var handler = new FakeHandler(HttpStatusCode.OK, content);
        var progress = new List<double>();

        var path = await downloader.Download(Api(handler), AssetFor(content), _folder, new Recorder(progress)).ToTask();

        await Assert.That(await File.ReadAllBytesAsync(path)).IsEquivalentTo(content);
        await Assert.That(handler.Requested).IsEqualTo("/glennawatson/HyperPDF/releases/download/1.3.0/HyperPDF-1.3.0-x86_64.AppImage");
        await Assert.That(progress[^1]).IsEqualTo(1D);
        await Assert.That(Directory.GetFiles(_folder, "*.part")).IsEmpty();
    }

    /// <summary>Verifies that a file that does not match its digest is thrown away.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Download_DiscardsAFileThatDoesNotMatch()
    {
        byte[] content = [1, 2, 3, 4, 5, 6, 7, 8];
        using var downloader = new UpdateDownloader(ListFile);
        using var handler = new FakeHandler(HttpStatusCode.OK, Damaged);

        await Assert.That(() => downloader.Download(Api(handler), AssetFor(content), _folder, new Recorder([])).ToTask()).Throws<InvalidDataException>();
        await Assert.That(Directory.GetFiles(_folder)).IsEmpty();
    }

    /// <summary>Makes a release list client.</summary>
    /// <param name="handler">The fake server.</param>
    /// <returns>The client.</returns>
    private static IGitHubReleasesApi Releases(FakeHandler handler) =>
        RefitClients.CreateGitHubReleasesApi(new(handler, false) { BaseAddress = ApiHost });

    /// <summary>Makes a client for the release files' host.</summary>
    /// <param name="handler">The fake server.</param>
    /// <returns>The client.</returns>
    private static Http.Remote.IRemoteDocumentApi Api(FakeHandler handler) =>
        RefitClients.CreateRemoteDocumentApi(new(handler, false) { BaseAddress = new("https://github.com") });

    /// <summary>Describes the AppImage of release 1.3.0 holding some bytes.</summary>
    /// <param name="content">The bytes.</param>
    /// <returns>The file.</returns>
    private static UpdateAsset AssetFor(byte[] content) =>
        new(
            "HyperPDF-1.3.0-x86_64.AppImage",
            new("https://github.com/glennawatson/HyperPDF/releases/download/1.3.0/HyperPDF-1.3.0-x86_64.AppImage"),
            content.Length,
            Convert.ToHexStringLower(SHA256.HashData(content)));

    /// <summary>Answers every request with one status and body, and records the last request.</summary>
    /// <param name="status">The status.</param>
    /// <param name="body">The body.</param>
    private sealed class FakeHandler(HttpStatusCode status, byte[] body) : HttpMessageHandler
    {
        /// <summary>Gets the path and query of the last request.</summary>
        public string Requested { get; private set; } = string.Empty;

        /// <summary>Gets the user agent of the last request.</summary>
        public string UserAgent { get; private set; } = string.Empty;

        /// <inheritdoc/>
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requested = request.RequestUri!.PathAndQuery;
            UserAgent = request.Headers.UserAgent.ToString();
            return Task.FromResult(new HttpResponseMessage(status) { Content = new ByteArrayContent(body) });
        }
    }

    /// <summary>Records each fraction reported, straight away.</summary>
    /// <param name="values">Where the fractions go.</param>
    private sealed class Recorder(List<double> values) : IProgress<double>
    {
        /// <inheritdoc/>
        public void Report(double value) => values.Add(value);
    }
}
