// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Http;
using HyperPdf.Http.Remote;
using ReactiveUI.Primitives;

namespace HyperPdf.Core.Tests;

/// <summary>Tests that a server that gives no answer fails a request the way the app expects, so the reader is told.</summary>
public sealed class RequestFailureMixinsTests
{
    /// <summary>The name of the folder downloads would go to.</summary>
    private const string Folder = "hyperpdf-unreachable";

    /// <summary>The address of a server that does not exist: nothing listens on the port.</summary>
    private static readonly Uri Nowhere = new("http://127.0.0.1:1/file.pdf");

    /// <summary>Downloading from a server that cannot be reached fails as a web request.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task UnreachableServerFailsTheDownload(CancellationToken token)
    {
        using var downloader = new RemoteDocumentDownloader(Path.Combine(Path.GetTempPath(), Folder));

        await Assert.That(() => downloader.Download(Nowhere).ToTask(token)).Throws<HttpRequestException>();
    }

    /// <summary>A server that does not answer in time fails the request with the reason.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task SlowServerFailsTheRequest(CancellationToken token)
    {
        using var handler = new FailingHandler(new TimeoutException("Too slow"));
        var api = RefitClients.CreateRemoteDocumentApi(new(handler, false) { BaseAddress = Nowhere });

        var error = await Assert.That(() => api.Download("file.pdf").WithHttpFailures().ToTask(token)).Throws<HttpRequestException>();

        await Assert.That(error!.Message).IsEqualTo("Too slow");
        await Assert.That(error.InnerException).IsTypeOf<TimeoutException>();
    }

    /// <summary>A server that never answers a request.</summary>
    /// <param name="failure">How each request fails.</param>
    private sealed class FailingHandler(Exception failure) : HttpMessageHandler
    {
        /// <inheritdoc/>
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromException<HttpResponseMessage>(failure);
    }
}
