// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers;
using System.IO.Compression;

namespace HyperPdf.Core.Compat;

/// <summary>Inflates zlib data from a span, returning the decoded bytes so far when input is truncated.</summary>
internal static class ZLibInflate
{
    /// <summary>The usual compression ratio, used to size the first output buffer.</summary>
    private const int ExpectedRatio = 4;

    /// <summary>The smallest output buffer.</summary>
    private const int MinimumBuffer = 256;

    /// <summary>Inflates zlib data.</summary>
    /// <param name="source">The compressed bytes.</param>
    /// <returns>The decoded bytes.</returns>
    /// <exception cref="InvalidDataException">The data is not zlib data, or is damaged.</exception>
    internal static byte[] ToArray(ReadOnlySpan<byte> source)
    {
        using var decoder = new ZLibDecoder();
        var buffer = ArrayPool<byte>.Shared.Rent(Math.Max(MinimumBuffer, source.Length * ExpectedRatio));
        try
        {
            var written = 0;
            while (true)
            {
                var status = decoder.Decompress(source, buffer.AsSpan(written), out var consumed, out var produced);
                source = source[consumed..];
                written += produced;
                if (status == OperationStatus.InvalidData)
                {
                    throw new InvalidDataException("The compressed data is damaged.");
                }

                if (status != OperationStatus.DestinationTooSmall)
                {
                    // The data ended, or stopped early. What was decoded is given back either way, as the stream reader does.
                    return buffer.AsSpan(0, written).ToArray();
                }

                var larger = ArrayPool<byte>.Shared.Rent(buffer.Length + buffer.Length);
                buffer.AsSpan(0, written).CopyTo(larger);
                ArrayPool<byte>.Shared.Return(buffer);
                buffer = larger;
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }
}
