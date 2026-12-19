// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace HyperPdf.Http.Remote;

/// <summary>
/// A read-only, seekable stream over a document on a web server, filled by range requests so only the parts that are read cross the
/// network. A PDF reader that opens it reads the end of the file for the cross-reference table first and then each page's objects,
/// so a large file shows its first page after a few small requests instead of after the whole download.
/// </summary>
/// <remarks>
/// This talks to <see cref="HttpClient"/> directly, not through Refit, because the library's byte source needs a synchronous read
/// as well as an asynchronous one and Refit only has asynchronous calls.
/// </remarks>
[DebuggerDisplay("HttpRangeStream: {_address} at {_position} of {Length}")]
public sealed class HttpRangeStream : Stream
{
    /// <summary>The client, which this stream owns.</summary>
    private readonly HttpClient _client;

    /// <summary>The document's address.</summary>
    private readonly Uri _address;

    /// <summary>The current position.</summary>
    private long _position;

    /// <summary>Initializes a new instance of the <see cref="HttpRangeStream"/> class.</summary>
    /// <param name="client">The client, which the stream disposes.</param>
    /// <param name="address">The document's address.</param>
    /// <param name="length">The document's length in bytes.</param>
    private HttpRangeStream(HttpClient client, Uri address, long length)
    {
        _client = client;
        _address = address;
        Length = length;
    }

    /// <inheritdoc/>
    public override bool CanRead => true;

    /// <inheritdoc/>
    public override bool CanSeek => true;

    /// <inheritdoc/>
    public override bool CanWrite => false;

    /// <inheritdoc/>
    public override long Length { get; }

    /// <inheritdoc/>
    public override long Position
    {
        get => _position;
        set => Seek(value, SeekOrigin.Begin);
    }

    /// <summary>Opens a document if its server answers range requests.</summary>
    /// <param name="address">The document's absolute <c>http</c> or <c>https</c> address.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The stream, or <see langword="null"/> when the server does not support range requests or the document is empty, so the caller should download it whole.</returns>
    /// <exception cref="ArgumentException">The address is not an <c>http</c> or <c>https</c> address.</exception>
    /// <exception cref="HttpRequestException">The server could not be reached or refused the request.</exception>
    public static async Task<HttpRangeStream?> TryOpenAsync(Uri address, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (!address.IsAbsoluteUri || (address.Scheme != Uri.UriSchemeHttps && address.Scheme != Uri.UriSchemeHttp))
        {
            throw new ArgumentException("The address must be an absolute http or https address.", nameof(address));
        }

        var client = new HttpClient();
        HttpRangeStream? opened = null;
        try
        {
            using var request = RangeReplies.CreateRequest(address, 0, 0);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            _ = response.EnsureSuccessStatusCode();
            var length = RangeReplies.ReadTotalLength(response);
            if (length > 0)
            {
                opened = new(client, address, length);
            }
        }
        finally
        {
            // A stream that was made owns the client; every other way out, a failure or a length that is not known, disposes it here.
            if (opened is null)
            {
                client.Dispose();
            }
        }

        return opened;
    }

    /// <inheritdoc/>
    public override void Flush()
    {
        // Nothing is written.
    }

    /// <inheritdoc/>
    public override int Read(byte[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        return Read(buffer.AsSpan(offset, count));
    }

    /// <inheritdoc/>
    public override int Read(Span<byte> buffer)
    {
        var count = (int)Math.Min(buffer.Length, Length - _position);
        if (count <= 0)
        {
            return 0;
        }

        using var request = RangeReplies.CreateRequest(_address, _position, _position + count - 1);
        using var response = _client.Send(request, HttpCompletionOption.ResponseHeadersRead);
        var content = RangeReplies.CheckAnswer(response, _position);
        using var body = content.ReadAsStream();
        var read = body.ReadAtLeast(buffer[..count], count, false);
        _position += read;
        return read;
    }

    /// <inheritdoc/>
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        return ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }

    /// <inheritdoc/>
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        var count = (int)Math.Min(buffer.Length, Length - _position);
        if (count <= 0)
        {
            return 0;
        }

        using var request = RangeReplies.CreateRequest(_address, _position, _position + count - 1);
        using var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        var content = RangeReplies.CheckAnswer(response, _position);
        var body = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using (body.ConfigureAwait(false))
        {
            var read = await body.ReadAtLeastAsync(buffer[..count], count, false, cancellationToken).ConfigureAwait(false);
            _position += read;
            return read;
        }
    }

    /// <inheritdoc/>
    public override long Seek(long offset, SeekOrigin origin)
    {
        var target = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => _position + offset,
            _ => Length + offset,
        };

        ArgumentOutOfRangeException.ThrowIfNegative(target, nameof(offset));
        _position = target;
        return target;
    }

    /// <inheritdoc/>
    public override void SetLength(long value) => throw new NotSupportedException("The stream is read only.");

    /// <inheritdoc/>
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException("The stream is read only.");

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _client.Dispose();
        }

        base.Dispose(disposing);
    }
}
