// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Annotations;

namespace HyperPdf.ViewModels.Markup;

/// <summary>Picks what is remembered of a mark placed on a page.</summary>
internal static class RememberedMarks
{
    /// <summary>Picks what to remember after the mark window closes.</summary>
    /// <param name="request">The window's state.</param>
    /// <param name="mark">The mark the user chose to use, or <see langword="null"/> when they cancelled.</param>
    /// <param name="remembered">The mark remembered before the window opened.</param>
    /// <returns>The mark to remember, or <see langword="null"/> to remember none.</returns>
    internal static SignatureMark? ToRemember(SignatureMarkViewModel request, SignatureMark? mark, SignatureMark? remembered)
    {
        if (mark is not null)
        {
            return request.Remember ? mark : null;
        }

        // Forgetting is its own choice, so it holds even when the window is cancelled.
        return request.Forgotten ? null : remembered;
    }
}
