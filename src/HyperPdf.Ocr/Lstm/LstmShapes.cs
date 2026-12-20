// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Ocr.Lstm;

/// <summary>Finds the input shape in a model's layers.</summary>
internal static class LstmShapes
{
    /// <summary>Finds the shape of the input layer, which opens every model.</summary>
    /// <param name="network">The network.</param>
    /// <returns>The shape.</returns>
    /// <exception cref="InvalidDataException">The network does not start with an input layer.</exception>
    internal static InputShape FindShape(NetworkLayer network)
    {
        var layer = network;
        while (layer is SeriesLayer series && series.Layers.Length > 0)
        {
            layer = series.Layers[0];
        }

        return layer is InputLayer input ? input.Shape : throw new InvalidDataException("The network does not start with an input layer.");
    }
}
