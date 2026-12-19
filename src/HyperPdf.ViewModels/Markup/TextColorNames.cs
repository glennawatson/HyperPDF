// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace HyperPdf.ViewModels.Markup;

/// <summary>Names the colours offered for text and finds the closest one.</summary>
internal static class TextColorNames
{
    /// <summary>Lists the names of the colours offered.</summary>
    /// <returns>The names.</returns>
    internal static string[] Names()
    {
        var names = new string[AnnotationsViewModel.TextColors.Length];
        for (var i = 0; i < names.Length; i++)
        {
            names[i] = AnnotationsViewModel.TextColors[i].NameKey;
        }

        return names;
    }

    /// <summary>Finds a colour among those offered.</summary>
    /// <param name="color">The colour.</param>
    /// <returns>Its index, or -1.</returns>
    internal static int IndexOfColor(uint color)
    {
        for (var i = 0; i < AnnotationsViewModel.TextColors.Length; i++)
        {
            if (AnnotationsViewModel.TextColors[i].Color == color)
            {
                return i;
            }
        }

        return -1;
    }
}
