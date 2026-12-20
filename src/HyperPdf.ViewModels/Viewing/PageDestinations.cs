// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace HyperPdf.ViewModels.Viewing;

/// <summary>Turns the places the reader asks the pages to scroll to into the page the page view shows.</summary>
internal static class PageDestinations
{
    /// <summary>Gets the page the page view scrolls to for a request. The page view scrolls to its current page, so this is the value to set it to.</summary>
    /// <param name="place">The request.</param>
    /// <param name="pageCount">The pages in the document.</param>
    /// <returns>The zero based page, kept inside the document.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int PageFor(in NavigationRequest place, int pageCount) => Math.Clamp(place.PageIndex, 0, Math.Max(0, pageCount - 1));
}
