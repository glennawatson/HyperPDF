// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdf.Core.Forms;
using HyperPdf.Desktop.Views;
using HyperPdf.ViewModels.Viewing;
using HyperPresentation.Controls.Elements;
using HyperPresentation.Controls.Sheets;
using HyperPresentation.Rendering.Cpu;
using Microsoft.Extensions.Logging.Abstractions;
using ReactiveUI.Primitives;

namespace HyperPdf.Desktop.Tests;

/// <summary>Clicks form fields on a bound document tab and checks the pop-up that fills them in.</summary>
public sealed class FieldPopupTests
{
    /// <summary>The text typed into a field.</summary>
    private const string Typed = "Hello";

    /// <summary>Divides a side to find its middle.</summary>
    private const int Halves = 2;

    /// <summary>Verifies that clicking a text field opens its editor, and Done writes the typed text into the field.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task ClickingATextField_OpensTheEditor_AndDoneWritesTheText(CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithTabAsync(
            static async (tab, token) =>
            {
                _ = await tab.FormDesign.AddTextFieldCommand.Execute().ToTask(token);
                var field = await FieldAsync(tab, FormFieldKind.Text);
                using var backend = new CpuRenderBackend(static (_, _, _) => { });
                backend.Resize(new(ViewPictures.Width, ViewPictures.Height));
                var view = new DocumentTabView();
                using var bindings = view.Bind(tab, NullLogger.Instance);
                IElement? opened = null;
                IElement? closed = null;

                await ViewPictures.DrawAsync(
                    backend,
                    view.Content,
                    "field-popup.png",
                    host =>
                    {
                        Click(tab, field);
                        opened = host.Popup;
                        tab.Forms.EditText = Typed;
                        tab.Forms.FinishFieldCommand.Execute().Subscribe(static _ => { }).Dispose();
                        closed = host.Popup;
                    },
                    token);

                var written = await FieldAsync(tab, FormFieldKind.Text);
                await Assert.That(opened).IsTypeOf<Popover>();
                await Assert.That(closed).IsNull();
                await Assert.That(written.Value).IsEqualTo(Typed);
            },
            cancellationToken);

    /// <summary>Verifies that clicking a drop down lists its choices, and taking one chooses it.</summary>
    /// <param name="cancellationToken">Ends the test early.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public Task ClickingADropDown_ListsTheChoices_AndTakingOneChoosesIt(CancellationToken cancellationToken) =>
        ToolBarViewsTests.WithTabAsync(
            static async (tab, token) =>
            {
                _ = await tab.FormDesign.AddDropDownCommand.Execute().ToTask(token);
                var field = await FieldAsync(tab, FormFieldKind.ComboBox);
                using var backend = new CpuRenderBackend(static (_, _, _) => { });
                backend.Resize(new(ViewPictures.Width, ViewPictures.Height));
                var view = new DocumentTabView();
                using var bindings = view.Bind(tab, NullLogger.Instance);
                IElement? opened = null;
                var listed = 0;

                await ViewPictures.DrawAsync(
                    backend,
                    view.Content,
                    "field-choices.png",
                    host =>
                    {
                        Click(tab, field);
                        opened = host.Popup;
                        listed = tab.Forms.Choices.Length;
                        tab.Forms.MarkedChoice = tab.Forms.Choices[^1];
                        tab.Forms.TakeChoiceCommand.Execute().Subscribe(static _ => { }).Dispose();
                    },
                    token);

                var chosen = await FieldAsync(tab, FormFieldKind.ComboBox);
                await Assert.That(opened).IsTypeOf<Popover>();
                await Assert.That(listed).IsGreaterThan(1);
                await Assert.That(chosen.SelectedOption).IsEqualTo(listed - 1);
            },
            cancellationToken);

    /// <summary>Finds the first field of a kind in the open document.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="kind">The kind.</param>
    /// <returns>The field.</returns>
    private static Task<FormField> FieldAsync(DocumentTabViewModel tab, FormFieldKind kind)
    {
        var fields = new List<FormField>();
        DocumentFeature<IFormFiller>.Get(tab.TryGetDocument())!.GetFields(0, fields);
        return Task.FromResult(fields.Find(field => field.Kind == kind)!);
    }

    /// <summary>Clicks the middle of a field.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="field">The field.</param>
    private static void Click(DocumentTabViewModel tab, FormField field)
    {
        var bounds = field.Bounds;
        var point = new SheetPoint(field.PageIndex, bounds.Left + (bounds.Width / Halves), bounds.Top + (bounds.Height / Halves));
        tab.ClickPageCommand.Execute(point).Subscribe(static _ => { }).Dispose();
    }
}
