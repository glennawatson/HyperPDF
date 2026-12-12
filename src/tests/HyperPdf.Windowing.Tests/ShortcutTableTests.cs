// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Viewer.Chrome;
using HyperPresentation.Core.Input;

namespace HyperPdf.Windowing.Tests;

/// <summary>Checks that the window's shortcut keys include the ones the Avalonia app had.</summary>
public sealed class ShortcutTableTests
{
    /// <summary>The shortcuts for modes and reloading, which the first native window left out, are bound.</summary>
    /// <param name="key">The key.</param>
    /// <param name="modifiers">The modifier keys.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(Key.F5, KeyModifiers.None)]
    [Arguments(Key.F5, KeyModifiers.Shift)]
    [Arguments(Key.H, KeyModifiers.Control)]
    [Arguments(Key.H, KeyModifiers.Control | KeyModifiers.Shift)]
    [Arguments(Key.M, KeyModifiers.Control | KeyModifiers.Shift)]
    [Arguments(Key.Escape, KeyModifiers.None)]
    [Arguments(Key.Delete, KeyModifiers.None)]
    [Arguments(Key.F2, KeyModifiers.None)]
    [Arguments(Key.Up, KeyModifiers.Control | KeyModifiers.Shift)]
    [Arguments(Key.Down, KeyModifiers.Control | KeyModifiers.Shift)]
    [Arguments(Key.Left, KeyModifiers.Control | KeyModifiers.Shift)]
    [Arguments(Key.Right, KeyModifiers.Control | KeyModifiers.Shift)]
    public async Task RestoredShortcutsAreBound(Key key, KeyModifiers modifiers) =>
        await Assert.That(Shortcuts.IsBound(key, modifiers)).IsTrue();

    /// <summary>A key nothing is bound to is not in the table.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task UnboundKeyIsNotInTheTable() =>
        await Assert.That(Shortcuts.IsBound(Key.H, KeyModifiers.Alt)).IsFalse();
}
