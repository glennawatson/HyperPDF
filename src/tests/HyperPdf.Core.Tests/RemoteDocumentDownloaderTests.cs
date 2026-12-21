// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;
using System.Text;
using HyperPdf.Http.Remote;
using ReactiveUI.Primitives;

namespace HyperPdf.Core.Tests;

/// <summary>Tests that a document downloads from a web server into the download folder, and that a refused or oversized one fails.</summary>
public sealed class RemoteDocumentDownloaderTests : IDisposable
{
    /// <summary>The body the server sends.</summary>
    private static readonly byte[] Document = "%PDF-1.7 remote document"u8.ToArray();

    /// <summary>The folder downloads go to.</summary>
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("hyperpdf-download-");

    /// <inheritdoc/>
    public void Dispose() => _folder.Delete(true);

    /// <summary>The document is saved under the name in its address, with the body the server sent.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task DownloadSavesTheDocumentUnderItsName(CancellationToken token)
    {
        using var server = new OneResponseServer(LoopbackResponses.Ok(Document));
        var serving = server.ServeAsync(token);
        using var downloader = new RemoteDocumentDownloader(_folder.FullName);

        var path = await downloader.Download(new(server.Address, "files/report.pdf")).ToTask(token);
        await serving;

        await Assert.That(path).IsEqualTo(Path.Combine(_folder.FullName, "report.pdf"));
        await Assert.That(await File.ReadAllBytesAsync(path, token)).IsEquivalentTo(Document);
    }

    /// <summary>An address with no file name gets a made-up name, so the document is still saved.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task DownloadWithoutANameMakesOneUp(CancellationToken token)
    {
        using var server = new OneResponseServer(LoopbackResponses.Ok(Document));
        var serving = server.ServeAsync(token);
        using var downloader = new RemoteDocumentDownloader(_folder.FullName);

        var path = await downloader.Download(server.Address).ToTask(token);
        await serving;

        await Assert.That(Path.GetDirectoryName(path)).IsEqualTo(_folder.FullName);
        await Assert.That(Path.GetExtension(path)).IsEqualTo(".pdf");
        await Assert.That(await File.ReadAllBytesAsync(path, token)).IsEquivalentTo(Document);
    }

    /// <summary>A server that refuses the request fails the download as a web request.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task RefusedRequestFailsTheDownload(CancellationToken token)
    {
        using var server = new OneResponseServer(LoopbackResponses.NotFound());
        var serving = server.ServeAsync(token);
        using var downloader = new RemoteDocumentDownloader(_folder.FullName);

        await Assert.That(() => downloader.Download(new(server.Address, "missing.pdf")).ToTask(token)).Throws<HttpRequestException>();
        await serving;

        await Assert.That(_folder.GetFiles()).IsEmpty();
    }

    /// <summary>A document larger than the limit is refused before any of it is saved.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task OversizedDocumentIsRefused(CancellationToken token)
    {
        using var server = new OneResponseServer(LoopbackResponses.Oversized());
        var serving = server.ServeAsync(token);
        using var downloader = new RemoteDocumentDownloader(_folder.FullName);

        await Assert.That(() => downloader.Download(new(server.Address, "huge.pdf")).ToTask(token)).Throws<InvalidDataException>();
        await serving;

        await Assert.That(_folder.GetFiles()).IsEmpty();
    }

    /// <summary>The raw HTTP responses the test server sends.</summary>
    private static class LoopbackResponses
    {
        /// <summary>A length larger than the downloader accepts.</summary>
        private const long OversizedLength = 600L * 1024 * 1024;

        /// <summary>Makes a successful response carrying a body.</summary>
        /// <param name="body">The body.</param>
        /// <returns>The response bytes.</returns>
        internal static byte[] Ok(byte[] body) =>
            [.. Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: application/pdf\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n"), .. body];

        /// <summary>Makes a response saying the document does not exist.</summary>
        /// <returns>The response bytes.</returns>
        internal static byte[] NotFound() => "HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"u8.ToArray();

        /// <summary>Makes a response announcing a document over the limit, without sending it.</summary>
        /// <returns>The response bytes.</returns>
        internal static byte[] Oversized() =>
            Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: application/pdf\r\nContent-Length: {OversizedLength}\r\nConnection: close\r\n\r\n");
    }

    /// <summary>A web server on the loopback address that answers one request with a fixed response.</summary>
    /// <param name="response">The response bytes.</param>
    private sealed class OneResponseServer(byte[] response) : IDisposable
    {
        /// <summary>The largest request the server reads.</summary>
        private const int RequestLimit = 16 * 1024;

        /// <summary>The listener, on a free port.</summary>
        private readonly TcpListener _listener = StartListener();

        /// <summary>Gets the server's address.</summary>
        internal Uri Address => new($"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/");

        /// <summary>Gets the bytes that end the request headers.</summary>
        private static ReadOnlySpan<byte> HeaderEnd => "\r\n\r\n"u8;

        /// <inheritdoc/>
        public void Dispose() => _listener.Dispose();

        /// <summary>Accepts one connection, reads its request headers and sends the response.</summary>
        /// <param name="token">Stops the server.</param>
        /// <returns>A task that completes once the response is sent.</returns>
        internal async Task ServeAsync(CancellationToken token)
        {
            using var client = await _listener.AcceptTcpClientAsync(token);
            var stream = client.GetStream();
            var request = new byte[RequestLimit];
            var length = 0;
            while (request.AsSpan(0, length).IndexOf(HeaderEnd) < 0 && length < request.Length)
            {
                var read = await stream.ReadAsync(request.AsMemory(length), token);
                if (read == 0)
                {
                    return;
                }

                length += read;
            }

            await stream.WriteAsync(response, token);
        }

        /// <summary>Starts a listener on a free loopback port.</summary>
        /// <returns>The listener.</returns>
        private static TcpListener StartListener()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            return listener;
        }
    }
}
