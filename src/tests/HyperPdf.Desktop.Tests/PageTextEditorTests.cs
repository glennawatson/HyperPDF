// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Annotations;
using HyperPdf.Core.Documents;
using HyperPdf.Desktop.Views;
using HyperPdf.ViewModels.Markup;
using HyperPdf.ViewModels.Viewing;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Core.Input;
using HyperPresentation.Rendering.Cpu;
using HyperPresentation.Windowing.Windows;
using Microsoft.Extensions.Logging.Abstractions;
using ReactiveUI.Primitives;

namespace HyperPdf.Desktop.Tests;

/// <summary>Types on the pages of a bound document tab: new text, the page's own text, and the corrections offered for it.</summary>
public sealed class PageTextEditorTests
{
    /// <summary>A place on the first page to write at.</summary>
    private const int TextAt = 100;

    /// <summary>A place in the window outside every editor, over the pages.</summary>
    private const int Outside = 8;

    /// <summary>The width of the side panel, so an editor further across is over the pages.</summary>
    private const double SidePanelWidth = 310;

    /// <summary>Divides a side to find its middle.</summary>
    private const int Halves = 2;

    /// <summary>Text with a misspelled word.</summary>
    private const string Misspelled = "please recieve";

    /// <summary>The text once its word is corrected.</summary>
    private const string Corrected = "please receive";

    /// <summary>Verifies that typing on the page opens an editor over the place, and Done writes the text there.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task TypingOnThePage_OpensAnEditorThere_AndDoneWritesTheText(CancellationToken cancellationToken) =>
        WithHostAsync(
            "page-text-editor.png",
            static (tab, host) =>
            {
                Start(tab);
                tab.Annotations.EditingText = Misspelled;
            },
            static async (tab, host) =>
            {
                var popup = host.Popup;
                tab.Annotations.FinishTextCommand.Execute().Subscribe(static _ => { }).Dispose();

                await Assert.That(popup).IsTypeOf<Popover>();
                await Assert.That(popup!.Bounds.X).IsGreaterThan(SidePanelWidth);
                await Assert.That(host.Popup).IsNull();
                await Assert.That(tab.Annotations.Items.Any(static item => item.Annotation.Kind == AnnotationKind.TextBox)).IsTrue();
            },
            cancellationToken);

    /// <summary>Verifies that Escape drops the text, as Cancel does.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task EscapeInTheEditor_DropsTheText(CancellationToken cancellationToken) =>
        WithHostAsync(
            "page-text-escape.png",
            static (tab, host) =>
            {
                Start(tab);
                tab.Annotations.EditingText = Corrected;
                _ = ElementInput.Handle(host, new(WindowEventKind.KeyDown, 0, 0, (uint)Key.Escape, (uint)KeyModifiers.None));
            },
            static async (tab, host) =>
            {
                await Assert.That(host.Popup).IsNull();
                await Assert.That(tab.Annotations.IsEditingText).IsFalse();
                await Assert.That(tab.Annotations.Items.Any(static item => item.Annotation.Kind == AnnotationKind.TextBox)).IsFalse();
            },
            cancellationToken);

    /// <summary>Verifies that a press outside the editor keeps the text.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task APressOutsideTheEditor_KeepsTheText(CancellationToken cancellationToken) =>
        WithHostAsync(
            "page-text-outside.png",
            static (tab, host) =>
            {
                Start(tab);
                tab.Annotations.EditingText = Corrected;
                _ = ElementInput.Handle(host, new(WindowEventKind.PointerDown, ViewPictures.Width - Outside, ViewPictures.Height - Outside, (uint)PointerButtons.Left, 0));
            },
            static async (tab, host) =>
            {
                await Assert.That(tab.Annotations.IsEditingText).IsFalse();
                await Assert.That(tab.Annotations.Items.Any(static item => item.Annotation.Kind == AnnotationKind.TextBox)).IsTrue();
            },
            cancellationToken);

    /// <summary>Verifies that a misspelled word is underlined, and its first correction replaces it.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task AMisspelledWord_IsUnderlined_AndItsCorrectionReplacesIt(CancellationToken cancellationToken) =>
        WithHostAsync(
            "page-text-spelling.png",
            static (tab, host) =>
            {
                Start(tab);
                tab.Annotations.EditingText = Misspelled;
            },
            static async (tab, host) =>
            {
                var underlined = ((TextField)((Popover)host.Popup!).Children.First(static child => child is TextField)).Underlines.Count;
                var first = tab.Annotations.Spelling.Choices[0];
                first.Runs.Execute(first.Fix);

                await Assert.That(underlined).IsEqualTo(1);
                await Assert.That(tab.Annotations.EditingText).IsEqualTo(Corrected);
                await Assert.That(tab.Annotations.Spelling.HasChoices).IsFalse();
            },
            cancellationToken);

    /// <summary>Verifies that keeping a word as it is spelled stops it being offered corrections.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task KeepingAWord_StopsTheOffer_AndLeavesTheText(CancellationToken cancellationToken) =>
        WithHostAsync(
            "page-text-kept.png",
            static (tab, host) =>
            {
                Start(tab);
                tab.Annotations.EditingText = Misspelled;
            },
            static async (tab, host) =>
            {
                var keep = tab.Annotations.Spelling.Choices[^1];
                keep.Runs.Execute(keep.Fix);

                await Assert.That(tab.Annotations.Spelling.Misspelled).IsEmpty();
                await Assert.That(tab.Annotations.Spelling.HasChoices).IsFalse();
                await Assert.That(tab.Annotations.EditingText).IsEqualTo(Misspelled);
            },
            cancellationToken);

    /// <summary>Verifies that retyping the page's own text opens an editor holding its words, and Cancel leaves the page as it was.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task RetypingThePagesText_OpensAnEditorWithItsWords_AndCancelClosesIt(CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithTabAsync(
            async (tab, token) =>
            {
                _ = await tab.ContentEdit.ToggleEditingCommand.Execute().ToTask(token);
                var objects = await DocumentFeature<IPageContentEditor>.Get(tab.TryGetDocument())!.ReadObjects(0).ToTask(token);
                var text = objects.First(static o => o.Kind == PageObjectKind.Text && o.Text.Length > 0);
                var middle = text.Bounds;
                _ = await tab.ContentEdit.Press(0, new(middle.Left + (middle.Width / Halves), middle.Top + (middle.Height / Halves)), false).ToTask(token);

                await WithHostAsync(
                    tab,
                    "page-text-retype.png",
                    static (editing, _) => editing.ContentEdit.EditPickedTextCommand.Execute().Subscribe(static _ => { }).Dispose(),
                    async (editing, host) =>
                    {
                        var words = (host.Popup as Popover)?.Children.OfType<TextField>().First().Text;
                        editing.ContentEdit.DropTextCommand.Execute().Subscribe(static _ => { }).Dispose();
                        var afterCancel = host.Popup;
                        editing.ContentEdit.EditPickedTextCommand.Execute().Subscribe(static _ => { }).Dispose();
                        var again = host.Popup;
                        _ = ElementInput.Handle(host, new(WindowEventKind.KeyDown, 0, 0, (uint)Key.Escape, (uint)KeyModifiers.None));

                        await Assert.That(words).IsEqualTo(text.Text);
                        await Assert.That(afterCancel).IsNull();
                        await Assert.That(again).IsTypeOf<Popover>();
                        await Assert.That(host.Popup).IsNull();
                        await Assert.That(editing.ContentEdit.TextEdit).IsNull();
                    },
                    token);
            },
            cancellationToken);

    /// <summary>Starts writing new text on the first page.</summary>
    /// <param name="tab">The tab.</param>
    private static void Start(DocumentTabViewModel tab) => tab.Annotations.TypeTextHereCommand.Execute(new(0, new(TextAt, TextAt))).Subscribe(static _ => { }).Dispose();

    /// <summary>Opens a sample document, draws it after an act, and checks the window.</summary>
    /// <param name="file">The picture's file name.</param>
    /// <param name="act">What to do before the picture is drawn.</param>
    /// <param name="check">The check.</param>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task that completes when the check is done.</returns>
    private static Task WithHostAsync(string file, Action<DocumentTabViewModel, ElementHost> act, Func<DocumentTabViewModel, ElementHost, Task> check, CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithTabAsync((tab, token) => WithHostAsync(tab, file, act, check, token), cancellationToken);

    /// <summary>Draws a document after an act, then draws it again around a check, so both what the act opened and its window are seen.</summary>
    /// <param name="tab">The document.</param>
    /// <param name="file">The picture's file name.</param>
    /// <param name="act">What to do before the picture is drawn.</param>
    /// <param name="check">The check.</param>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task that completes when the check is done.</returns>
    private static async Task WithHostAsync(
        DocumentTabViewModel tab,
        string file,
        Action<DocumentTabViewModel, ElementHost> act,
        Func<DocumentTabViewModel, ElementHost, Task> check,
        CancellationToken cancellationToken)
    {
        using var backend = new CpuRenderBackend(static (_, _, _) => { });
        backend.Resize(new(ViewPictures.Width, ViewPictures.Height));
        var view = new DocumentTabView();
        using var bindings = view.Bind(tab, NullLogger.Instance);
        await ViewPictures.DrawAsync(
            backend,
            view.Content,
            file,
            async host =>
            {
                await ViewPictures.SettleAsync(backend, host, tab.SheetRenderer, cancellationToken);
                act(tab, host);
            },
            host => check(tab, host),
            cancellationToken);
    }
}
