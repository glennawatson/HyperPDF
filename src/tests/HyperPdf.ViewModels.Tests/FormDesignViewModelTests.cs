// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using HyperPdf.Core.Documents;
using HyperPdf.Core.Forms;
using HyperPdf.TestAssets;
using HyperPdf.ViewModels;
using ReactiveUI.Primitives;

namespace HyperPdf.ViewModels.Tests;

/// <summary>Checks that preparing a form from the tab adds fields to the document.</summary>
public sealed class FormDesignViewModelTests
{
    /// <summary>The buttons in a pair of radio buttons.</summary>
    private const int RadioPair = 2;

    /// <summary>The number of fields the test adds.</summary>
    private const int AddedFields = 4;

    /// <summary>Adds a text field, a check box, a drop-down list and a button, which the form then lists with their own names.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task AddsFieldsToTheForm()
    {
        using var test = new TestServices();
        using var main = new MainViewModel(test.Services);
        await TestServices.OpenAndWaitAsync(main, [test.CreateDocument("form-design.pdf", TestPdf.CreateForm())]);
        var tab = main.SelectedTab!;
        var designer = DocumentFeature<IFormDesigner>.Get(tab.TryGetDocument())!;
        var before = (await designer.GetFields().ToTask()).Length;

        _ = await tab.FormDesign.AddTextFieldCommand.Execute().ToTask();
        _ = await tab.FormDesign.AddCheckBoxCommand.Execute().ToTask();
        _ = await tab.FormDesign.AddDropDownCommand.Execute().ToTask();
        _ = await tab.FormDesign.AddButtonCommand.Execute().ToTask();
        var fields = await designer.GetFields().ToTask();

        using (Assert.Multiple())
        {
            await Assert.That(fields.Length).IsEqualTo(before + AddedFields);
            await Assert.That(Array.Exists(fields, static f => f.Kind == FormFieldKind.CheckBox)).IsTrue();
            await Assert.That(Array.Exists(fields, static f => f.Kind == FormFieldKind.ComboBox)).IsTrue();
            await Assert.That(Array.Exists(fields, static f => f.Kind == FormFieldKind.PushButton)).IsTrue();
            await Assert.That(fields.Select(static f => f.Name).Distinct().Count()).IsEqualTo(fields.Length);
        }
    }

    /// <summary>A list box, a pair of radio buttons and a box to sign are added on a page that had no form.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task AddsListsRadioButtonsAndBoxesToSign(CancellationToken token)
    {
        using var pages = await OpenPages.TextAsync(1);
        var design = pages.Tab.FormDesign;

        _ = await design.AddListBoxCommand.Execute().ToTask(token);
        _ = await design.AddRadioButtonsCommand.Execute().ToTask(token);
        _ = await design.AddSignatureFieldCommand.Execute().ToTask(token);
        var fields = pages.FieldsOn(0);

        await Assert.That(design.IsAvailable).IsTrue();
        await Assert.That(fields.Count(static field => field.Kind == FormFieldKind.ListBox)).IsEqualTo(1);
        await Assert.That(fields.Count(static field => field.Kind == FormFieldKind.RadioButton)).IsEqualTo(RadioPair);
        await Assert.That(fields.Count(static field => field.Kind == FormFieldKind.Signature)).IsEqualTo(1);
        await Assert.That(design.Status).StartsWith("Added the field ");
    }

    /// <summary>The focused field is made required and read-only and back, and removed; with none picked it says to pick one.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task ChangesTheFocusedField(CancellationToken token)
    {
        using var pages = await OpenPages.TextAsync(1);
        var tab = pages.Tab;
        var design = tab.FormDesign;
        _ = await design.AddTextFieldCommand.Execute().ToTask(token);
        _ = await design.RemoveFocusedCommand.Execute().ToTask(token);
        var asked = design.Status;

        tab.Forms.Focus(pages.FieldsOn(0)[0]);
        _ = await design.ToggleRequiredCommand.Execute().ToTask(token);
        var required = pages.FieldsOn(0)[0].IsRequired;
        tab.Forms.Focus(pages.FieldsOn(0)[0]);
        _ = await design.ToggleRequiredCommand.Execute().ToTask(token);
        var optional = pages.FieldsOn(0)[0].IsRequired;
        tab.Forms.Focus(pages.FieldsOn(0)[0]);
        _ = await design.ToggleReadOnlyCommand.Execute().ToTask(token);
        var locked = pages.FieldsOn(0)[0].IsReadOnly;
        tab.Forms.Focus(pages.FieldsOn(0)[0]);
        _ = await design.ToggleReadOnlyCommand.Execute().ToTask(token);
        var open = pages.FieldsOn(0)[0].IsReadOnly;
        tab.Forms.Focus(pages.FieldsOn(0)[0]);
        _ = await design.RemoveFocusedCommand.Execute().ToTask(token);

        await Assert.That(asked).IsEqualTo("Click a field to pick it first.");
        await Assert.That(required).IsTrue();
        await Assert.That(optional).IsFalse();
        await Assert.That(locked).IsTrue();
        await Assert.That(open).IsFalse();
        await Assert.That(pages.FieldsOn(0)).IsEmpty();
        await Assert.That(design.Status).IsEqualTo("Removed the field.");
    }

    /// <summary>The order the Tab key visits the fields in is shown, changed and written; a page with one field has no order to change.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task ChangesTheTabOrder(CancellationToken token)
    {
        using var pages = await OpenPages.TextAsync(1);
        var design = pages.Tab.FormDesign;
        List<string> shown = [];
        using var window = design.ReviewTabOrderInteraction.RegisterHandler(context =>
        {
            shown.AddRange(context.Input.Stops.Select(static stop => stop.Name));
            context.Input.SelectedIndex = 0;
            context.Input.Move(1);
            context.SetOutput(true);
        });
        _ = await design.AddTextFieldCommand.Execute().ToTask(token);

        _ = await design.EditTabOrderCommand.Execute().ToTask(token);
        var alone = design.Status;
        _ = await design.AddCheckBoxCommand.Execute().ToTask(token);
        _ = await design.EditTabOrderCommand.Execute().ToTask(token);
        var written = design.Status;
        var first = shown.ToArray();
        shown.Clear();
        _ = await design.EditTabOrderCommand.Execute().ToTask(token);

        await Assert.That(alone).IsEqualTo("This page has fewer than two fillable fields.");
        await Assert.That(written).IsEqualTo("Changed the form's tab order on this page.");
        await Assert.That(shown.ToArray()).IsEquivalentTo(Enumerable.Reverse(first).ToArray());
        await Assert.That(design.TabOrderPreview).IsNull();
    }

    /// <summary>A page with no drawn boxes says so, and boxes that already have a field are not offered again.</summary>
    /// <param name="token">Cancels the test.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task DetectsOnlyEmptyBoxes(CancellationToken token)
    {
        using var plain = await OpenPages.TextAsync(1);
        _ = await plain.Tab.FormDesign.DetectFieldsCommand.Execute().ToTask(token);
        using var printed = await OpenPages.OpenAsync(TestPdf.CreateFlatForm());
        var design = printed.Tab.FormDesign;
        var offered = 0;
        using var review = design.ReviewDetectedFieldsInteraction.RegisterHandler(context =>
        {
            offered = context.Input.Regions.Count;
            context.Input.ChosenRows = [0];
            context.SetOutput(true);
        });

        _ = await design.DetectFieldsCommand.Execute().ToTask(token);
        var added = printed.FieldsOn(0).Count;
        var all = offered;
        offered = 0;
        _ = await design.DetectFieldsCommand.Execute().ToTask(token);

        await Assert.That(plain.Tab.FormDesign.Status).IsEqualTo("No blank fields were found on this page.");
        await Assert.That(added).IsGreaterThan(0);
        await Assert.That(offered).IsLessThan(all);
    }
}
