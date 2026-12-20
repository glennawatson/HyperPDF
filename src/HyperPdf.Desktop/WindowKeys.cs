// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using HyperPdf.ViewModels;
using HyperPdf.ViewModels.Services;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Controls.KeyBindings;

namespace HyperPdf.Desktop;

/// <summary>Does what the keys without a menu entry are for: typing a page number, and styling the text being typed on a page.</summary>
internal static class WindowKeys
{
    /// <summary>Follows the keys no control and no menu used.</summary>
    /// <param name="keys">The window's key table.</param>
    /// <param name="host">The window's elements.</param>
    /// <param name="page">The box a page number is typed in.</param>
    /// <param name="main">The window's view model.</param>
    /// <returns>The watch, which ends when disposed.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IDisposable Follow(KeyBindingRegistry keys, ElementHost host, TextField page, MainViewModel main) =>
        keys.Invoked.SubscribeSafe(binding => Run(binding.Action.Id, host, page, main), ErrorTrace.Write);

    /// <summary>Does what one action is for.</summary>
    /// <param name="action">The action's id.</param>
    /// <param name="host">The window's elements.</param>
    /// <param name="page">The box a page number is typed in.</param>
    /// <param name="main">The window's view model.</param>
    private static void Run(string action, ElementHost host, TextField page, MainViewModel main)
    {
        if (action == DesktopShortcuts.GoToPage)
        {
            if (ElementInput.IsUsable(page))
            {
                // The number is selected, so the one typed takes its place.
                page.MoveCaret(0);
                page.MoveCaret(page.Text.Length, true);
                host.Focus(page);
            }

            return;
        }

        if (main.SelectedTab?.AnnotationsInUse is not { IsEditingText: true } typing)
        {
            return;
        }

        if (action == DesktopShortcuts.Bold)
        {
            typing.IsBold = !typing.IsBold;
        }
        else if (action == DesktopShortcuts.Italic)
        {
            typing.IsItalic = !typing.IsItalic;
        }
        else if (action == DesktopShortcuts.Underline)
        {
            typing.IsUnderline = !typing.IsUnderline;
        }
    }
}
