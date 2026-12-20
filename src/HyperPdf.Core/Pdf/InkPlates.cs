// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.Engine;

/// <summary>Adds ink plates to a preview.</summary>
internal static class InkPlates
{
    /// <summary>Adds a plate's tints to the combined coverage.</summary>
    /// <param name="plate">The ink coverage of each pixel.</param>
    /// <param name="totals">The coverage at each pixel.</param>
    /// <param name="token">Cancels the counting.</param>
    internal static void AddPlate(ReadOnlySpan<byte> plate, Span<int> totals, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        for (var i = 0; i < totals.Length; i++)
        {
            totals[i] += plate[i];
        }
    }
}
