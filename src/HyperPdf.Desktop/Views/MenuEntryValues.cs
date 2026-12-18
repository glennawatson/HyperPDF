// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.ViewModels.Dialogs;

namespace HyperPdf.Desktop.Views;

/// <summary>Gives a menu item what a menu entry's kind asks of it.</summary>
public static class MenuEntryValues
{
    /// <summary>The set the radio entries of one menu share, so choosing one clears the others' dot.</summary>
    private const string RadioGroup = "choices";

    /// <summary>Gets whether an entry is a line between groups of entries.</summary>
    /// <param name="kind">The entry's kind.</param>
    /// <returns><see langword="true"/> for a separator.</returns>
    public static bool IsSeparator(MenuEntryKind kind) => kind == MenuEntryKind.Separator;

    /// <summary>Gets the set of choices an entry belongs to: one shared set for radio entries, none for any other.</summary>
    /// <param name="kind">The entry's kind.</param>
    /// <returns>The set's name, or empty for none.</returns>
    public static string GroupOf(MenuEntryKind kind) => kind == MenuEntryKind.RadioItem ? RadioGroup : string.Empty;
}
