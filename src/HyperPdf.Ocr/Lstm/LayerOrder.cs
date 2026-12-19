// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Ocr.Lstm;

/// <summary>Turns round the order a layer reads in.</summary>
internal static class LayerOrder
{
    /// <summary>Mirrors a picture.</summary>
    /// <param name="source">The picture.</param>
    /// <param name="horizontally">Whether to mirror left to right rather than top to bottom.</param>
    /// <param name="scratch">The working memory.</param>
    /// <returns>The mirrored picture.</returns>
    internal static FeatureMap Mirror(FeatureMap source, bool horizontally, RecognitionScratch scratch)
    {
        var result = scratch.RentMap(source.Height, source.Width, source.Depth);
        for (var y = 0; y < source.Height; y++)
        {
            for (var x = 0; x < source.Width; x++)
            {
                source.At(horizontally ? y : source.Height - 1 - y, horizontally ? source.Width - 1 - x : x).CopyTo(result.At(y, x));
            }
        }

        return result;
    }

    /// <summary>Swaps the rows and columns of a picture.</summary>
    /// <param name="source">The picture.</param>
    /// <param name="scratch">The working memory.</param>
    /// <returns>The transposed picture.</returns>
    internal static FeatureMap Transpose(FeatureMap source, RecognitionScratch scratch)
    {
        var result = scratch.RentMap(source.Width, source.Height, source.Depth);
        for (var y = 0; y < source.Height; y++)
        {
            for (var x = 0; x < source.Width; x++)
            {
                source.At(y, x).CopyTo(result.At(x, y));
            }
        }

        return result;
    }
}
