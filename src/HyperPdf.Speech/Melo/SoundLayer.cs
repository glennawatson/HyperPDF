// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace HyperPdf.Speech.Melo;

/// <summary>A weight matrix stored by rows.</summary>
/// <param name="Values">The values.</param>
/// <param name="Rows">The rows.</param>
/// <param name="Columns">The columns.</param>
[DebuggerDisplay("SoundLayer: {Rows}x{Columns}")]
internal sealed record SoundLayer(float[] Values, int Rows, int Columns)
{
    /// <summary>Gets a row.</summary>
    /// <param name="row">The row.</param>
    /// <returns>Its values.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal ReadOnlySpan<float> Row(int row) => Values.AsSpan(row * Columns, Columns);
}
