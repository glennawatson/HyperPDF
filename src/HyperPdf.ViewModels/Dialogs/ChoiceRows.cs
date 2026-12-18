// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.ViewModels.Dialogs;

/// <summary>Builds the row positions a list with check boxes is given.</summary>
public static class ChoiceRows
{
    /// <summary>Gives every row position of a list, in order.</summary>
    /// <param name="count">The number of rows.</param>
    /// <returns>The positions 0 to <paramref name="count"/> - 1.</returns>
    public static int[] All(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        var rows = new int[count];
        for (var i = 0; i < rows.Length; i++)
        {
            rows[i] = i;
        }

        return rows;
    }
}
