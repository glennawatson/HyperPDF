// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace HyperPdf.Viewer.Chrome.Forms;

/// <summary>The whole numbers a number row takes, and how far its buttons move it.</summary>
/// <param name="Minimum">The smallest number.</param>
/// <param name="Maximum">The largest number.</param>
/// <param name="Step">How far one press of a button moves the number.</param>
internal readonly record struct FormRange(int Minimum, int Maximum, int Step)
{
    /// <summary>Moves a number by steps, keeping it within the range.</summary>
    /// <param name="value">The number now.</param>
    /// <param name="steps">The steps to move, negative to go down.</param>
    /// <returns>The moved number.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal int Move(int value, int steps) => Math.Clamp(value + (steps * Step), Minimum, Maximum);
}
