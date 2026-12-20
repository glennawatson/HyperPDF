// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Ocr.Lstm;

/// <summary>Adds up the sizes of layers that run side by side.</summary>
internal static class LayerSizes
{
    /// <summary>Adds up the features the layers give.</summary>
    /// <param name="layers">The layers.</param>
    /// <returns>The total.</returns>
    internal static int SumOutputs(NetworkLayer[] layers)
    {
        var total = 0;
        foreach (var layer in layers)
        {
            total += layer.Outputs;
        }

        return total;
    }
}
