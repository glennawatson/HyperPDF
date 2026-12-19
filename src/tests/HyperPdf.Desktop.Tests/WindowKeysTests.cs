// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Desktop.Views;
using HyperPdf.ViewModels;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Core.Input;
using HyperPresentation.Rendering.Cpu;
using HyperPresentation.Windowing.Windows;
using Microsoft.Extensions.Logging.Abstractions;
using ReactiveUI.Primitives;

namespace HyperPdf.Desktop.Tests;

/// <summary>Presses the keys that have no menu entry in the bound main window.</summary>
public sealed class WindowKeysTests
{
    /// <summary>A place on the first page to write at.</summary>
    private const int TextAt = 100;

    /// <summary>Verifies that Control+L puts the keyboard in the page number box, with the number selected.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task ControlL_SelectsThePageNumber(CancellationToken cancellationToken) =>
        WithWindowAsync(
            static async window =>
            {
                Press(window.Host, Key.L);

                await Assert.That(window.Host.Focused).IsSameReferenceAs(window.View.Page);
                await Assert.That(window.View.Page.Text.Length).IsGreaterThan(0);
                await Assert.That(window.View.Page.SelectedText).IsEqualTo(window.View.Page.Text);
            },
            cancellationToken);

    /// <summary>Verifies that Control+L does nothing while the tool bar is put away in Reading Mode.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task ControlL_InReadingMode_LeavesTheKeyboardWhereItIs(CancellationToken cancellationToken) =>
        WithWindowAsync(
            static async window =>
            {
                window.Main.SelectedTab!.ReadModeCommand.Execute().Subscribe(static _ => { }).Dispose();
                _ = ElementLayout.Update(window.Host);

                Press(window.Host, Key.L);

                await Assert.That(window.Host.Focused).IsNotSameReferenceAs(window.View.Page);
            },
            cancellationToken);

    /// <summary>Verifies that the style keys style the text being typed and leave the page tone alone.</summary>
    /// <param name="key">The key pressed with Control.</param>
    /// <param name="bold">Whether the text becomes bold.</param>
    /// <param name="italic">Whether the text becomes italic.</param>
    /// <param name="underline">Whether the text becomes underlined.</param>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(Key.B, true, false, false)]
    [Arguments(Key.I, false, true, false)]
    [Arguments(Key.U, false, false, true)]
    public Task StyleKeys_WhileTyping_StyleTheText(Key key, bool bold, bool italic, bool underline, CancellationToken cancellationToken) =>
        WithWindowAsync(
            async window =>
            {
                var tone = window.Main.PageToneEnabled;
                var typing = window.Main.SelectedTab!.Annotations;
                typing.TypeTextHereCommand.Execute(new(0, new(TextAt, TextAt))).Subscribe(static _ => { }).Dispose();

                Press(window.Host, key);

                await Assert.That(typing.IsBold).IsEqualTo(bold);
                await Assert.That(typing.IsItalic).IsEqualTo(italic);
                await Assert.That(typing.IsUnderline).IsEqualTo(underline);
                await Assert.That(window.Main.PageToneEnabled).IsEqualTo(tone);

                Press(window.Host, key);

                await Assert.That(typing.IsBold || typing.IsItalic || typing.IsUnderline).IsFalse();
            },
            cancellationToken);

    /// <summary>Verifies that Control+I changes the page tone, and Control+B does nothing, when no text is being typed.</summary>
    /// <param name="used">Whether the annotation tools have been used in this document.</param>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public Task StyleKeys_WithoutTyping_LeaveTheTextStyleAlone(bool used, CancellationToken cancellationToken) =>
        WithWindowAsync(
            async window =>
            {
                var tone = window.Main.PageToneEnabled;
                var marks = used ? window.Main.SelectedTab!.Annotations : null;

                Press(window.Host, Key.I);
                Press(window.Host, Key.B);

                await Assert.That(window.Main.PageToneEnabled).IsEqualTo(!tone);
                await Assert.That(marks is { IsBold: true } or { IsItalic: true }).IsFalse();
            },
            cancellationToken);

    /// <summary>Presses a key with Control.</summary>
    /// <param name="host">The window's elements.</param>
    /// <param name="key">The key.</param>
    private static void Press(ElementHost host, Key key) =>
        _ = ElementKeyBindings.Handle(host, new(WindowEventKind.KeyDown, 0, 0, (uint)key, (uint)KeyModifiers.Control));

    /// <summary>Binds the main window to an open document, with the window's own keys followed.</summary>
    /// <param name="act">What to do with the window.</param>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task that completes when the act is done.</returns>
    private static Task WithWindowAsync(Func<KeyedWindow, Task> act, CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithMainAsync(
            async (main, token) =>
            {
                using var backend = new CpuRenderBackend(static (_, _, _) => { });
                backend.Resize(new(ViewPictures.Width, ViewPictures.Height));
                var view = new MainView();
                using var bindings = view.Bind(main, NullLogger.Instance);
                using var keys = DesktopShortcuts.Create();
                await ViewPictures.DrawAsync(
                    backend,
                    view.Content,
                    "window-keys.png",
                    async host =>
                    {
                        host.KeyBindings = keys;
                        using var following = WindowKeys.Follow(keys, host, view.Page, main);
                        await act(new(view, host, main));
                    },
                    token);
            },
            cancellationToken);

    /// <summary>The main window under test.</summary>
    /// <param name="View">Its layout.</param>
    /// <param name="Host">Its elements.</param>
    /// <param name="Main">Its view model.</param>
    private sealed record KeyedWindow(MainView View, ElementHost Host, MainViewModel Main);
}
