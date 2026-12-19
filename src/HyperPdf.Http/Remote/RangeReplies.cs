// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Net;

namespace HyperPdf.Http.Remote;

/// <summary>Asks a server for part of a file and checks its answer.</summary>
internal static class RangeReplies
{
    /// <summary>The unit of a range request.</summary>
    private const string RangeUnit = "bytes";

    /// <summary>Makes a request for part of a document.</summary>
    /// <param name="address">The document's address.</param>
    /// <param name="first">The offset of the first byte.</param>
    /// <param name="last">The offset of the last byte.</param>
    /// <returns>The request.</returns>
    internal static HttpRequestMessage CreateRequest(Uri address, long first, long last)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.Range = new(first, last) { Unit = RangeUnit };
        request.Headers.UserAgent.ParseAdd("HyperPDF");
        return request;
    }

    /// <summary>Reads the length of the whole document from an answer to a range request.</summary>
    /// <param name="response">The answer.</param>
    /// <returns>The length, or 0 when the server ignored the range and sent the whole document or did not say how long it is.</returns>
    internal static long ReadTotalLength(HttpResponseMessage response) =>
        response.StatusCode == HttpStatusCode.PartialContent && response.Content.Headers.ContentRange is { Length: { } total } ? total : 0;

    /// <summary>Checks that an answer holds the bytes that were asked for.</summary>
    /// <param name="response">The answer.</param>
    /// <param name="first">The offset of the first byte asked for.</param>
    /// <returns>The content to read.</returns>
    /// <exception cref="IOException">The server did not send the range that was asked for.</exception>
    internal static HttpContent CheckAnswer(HttpResponseMessage response, long first)
    {
        _ = response.EnsureSuccessStatusCode();
        return response.StatusCode == HttpStatusCode.PartialContent && response.Content.Headers.ContentRange?.From == first
            ? response.Content
            : throw new IOException(string.Create(CultureInfo.InvariantCulture, $"The server did not send the bytes that start at {first}."));
    }
}
