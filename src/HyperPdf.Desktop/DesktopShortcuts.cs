// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPresentation.Controls.Elements;
using HyperPresentation.Controls.KeyBindings;
using HyperPresentation.Core.Input;

namespace HyperPdf.Desktop;

/// <summary>The menu entries that answer to more than one key, which a menu item alone cannot say.</summary>
public static class DesktopShortcuts
{
    /// <summary>The heading the actions are filed under.</summary>
    private const string Category = "Menus";

    /// <summary>Gets the action id of redoing a change.</summary>
    public static string Redo { get; } = "edit.redo";

    /// <summary>Gets the action id of going to the next match.</summary>
    public static string FindNext { get; } = "edit.findNext";

    /// <summary>Gets the action id of going to the match before.</summary>
    public static string FindPrevious { get; } = "edit.findPrevious";

    /// <summary>Gets the action id of typing a page number to go to.</summary>
    public static string GoToPage { get; } = "go.page";

    /// <summary>Gets the action id of making the text being typed bold, or not.</summary>
    public static string Bold { get; } = "format.bold";

    /// <summary>Gets the action id of making the text being typed italic, or not.</summary>
    public static string Italic { get; } = "format.italic";

    /// <summary>Gets the action id of underlining the text being typed, or not.</summary>
    public static string Underline { get; } = "format.underline";

    /// <summary>Makes the key table a window reads, with every key of each action.</summary>
    /// <returns>The table.</returns>
    public static KeyBindingRegistry Create()
    {
        var keys = new KeyBindingRegistry();
        keys.Define(
        [
            KeyAction.ForApp(Redo, "Redo", Category, new KeyChord(Key.Y, KeyModifiers.Control), new KeyChord(Key.Z, KeyModifiers.Control | KeyModifiers.Shift)),
            KeyAction.ForApp(FindNext, "Find Next", Category, new KeyChord(Key.F3, KeyModifiers.None), new KeyChord(Key.G, KeyModifiers.Control)),
            KeyAction.ForApp(FindPrevious, "Find Previous", Category, new KeyChord(Key.F3, KeyModifiers.Shift), new KeyChord(Key.G, KeyModifiers.Control | KeyModifiers.Shift)),
            KeyAction.ForApp(GoToPage, "Go to Page", Category, new KeyChord(Key.L, KeyModifiers.Control)),
            KeyAction.ForApp(Bold, "Bold", Category, new KeyChord(Key.B, KeyModifiers.Control)),
            KeyAction.ForApp(Italic, "Italic", Category, new KeyChord(Key.I, KeyModifiers.Control)),
            KeyAction.ForApp(Underline, "Underline", Category, new KeyChord(Key.U, KeyModifiers.Control)),
        ]);
        return keys;
    }
}
