// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Desktop.Views;
using HyperPdf.ViewModels.Markup;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Core.Input;
using HyperPresentation.Rendering.Cpu;
using HyperPresentation.Windowing.Windows;
using Microsoft.Extensions.Logging.Abstractions;

namespace HyperPdf.Desktop.Tests;

/// <summary>Opens a note on a bound document tab and checks its pop-up.</summary>
public sealed class NotePopupTests
{
    /// <summary>A place on the first page to put a note.</summary>
    private const int NoteAt = 100;

    /// <summary>Verifies that starting a note opens its pop-up, and that closing the note closes it.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task StartingANote_OpensThePopup_AndClosingTheNoteClosesIt(CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithTabAsync(
            static async (tab, token) =>
            {
                using var backend = new CpuRenderBackend(static (_, _, _) => { });
                backend.Resize(new(ViewPictures.Width, ViewPictures.Height));
                var view = new DocumentTabView();
                using var bindings = view.Bind(tab, NullLogger.Instance);
                IElement? opened = null;
                IElement? closed = null;

                await ViewPictures.DrawAsync(
                    backend,
                    view.Content,
                    "note-popup.png",
                    host =>
                    {
                        _ = tab.Annotations.BeginNoteBubble(0, new(NoteAt, NoteAt));
                        opened = host.Popup;
                        tab.Annotations.CloseBubble();
                        closed = host.Popup;
                    },
                    token);

                await Assert.That(opened).IsTypeOf<Popover>();
                await Assert.That(closed).IsNull();
            },
            cancellationToken);

    /// <summary>Verifies that Escape on the pop-up puts the note away.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task EscapeOnThePopup_PutsTheNoteAway(CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithTabAsync(
            static async (tab, token) =>
            {
                using var backend = new CpuRenderBackend(static (_, _, _) => { });
                backend.Resize(new(ViewPictures.Width, ViewPictures.Height));
                var view = new DocumentTabView();
                using var bindings = view.Bind(tab, NullLogger.Instance);
                var before = false;
                IElement? after = null;

                await ViewPictures.DrawAsync(
                    backend,
                    view.Content,
                    "note-popup-escape.png",
                    host =>
                    {
                        _ = tab.Annotations.BeginNoteBubble(0, new(NoteAt, NoteAt));
                        before = tab.Annotations.HasBubble;
                        _ = ElementInput.Handle(host, new(WindowEventKind.KeyDown, 0, 0, (uint)Key.Escape, (uint)KeyModifiers.None));
                        after = host.Popup;
                    },
                    token);

                await Assert.That(before).IsTrue();
                await Assert.That(after).IsNull();
                await Assert.That(tab.Annotations.HasBubble).IsFalse();
            },
            cancellationToken);
}
