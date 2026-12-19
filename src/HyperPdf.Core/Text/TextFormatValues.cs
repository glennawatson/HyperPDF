// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace HyperPdf.Core.Text;

/// <summary>Compares the values of a text format exactly.</summary>
internal static class TextFormatValues
{
    /// <summary>Gets whether two numbers are exactly the same value, as clamping a value in range returns it unchanged.</summary>
    /// <param name="left">One number.</param>
    /// <param name="right">The other.</param>
    /// <returns><see langword="true"/> when the bits match.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool SameBits(float left, float right) => BitConverter.SingleToInt32Bits(left) == BitConverter.SingleToInt32Bits(right);
}
