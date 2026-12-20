// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPresentation.Controls.Elements;

namespace HyperPdf.Desktop.Tests;

/// <summary>Finds the list a window shows in its side panel.</summary>
internal static class ShownRows
{
    /// <summary>Finds the first list of rows that is on screen.</summary>
    /// <param name="element">The tree.</param>
    /// <returns>The list, or <see langword="null"/>.</returns>
    internal static IElement? Find(IElement element)
    {
        if (!element.IsVisible)
        {
            return null;
        }

        if (element is IRowView or ListView)
        {
            return element;
        }

        if (element is not IPanel panel)
        {
            return null;
        }

        foreach (var child in panel.Children)
        {
            if ((panel is not TabView tabs || tabs.SelectedPage == child) && Find(child) is { } found)
            {
                return found;
            }
        }

        return null;
    }
}
